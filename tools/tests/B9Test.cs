// Batch 9 (2026-11-18): RemoteWork rework (stage 2) and MoreRooms round 2. arg: ';'-separated steps.
// Three labs, cells written lab-relative x,y; origins in %TEMP%\ToolkitProbe\b9labs.txt, objects in b9obj.txt (InstanceIDs,
// survive save/load), Duplicants in b9dupes.txt (O operator, H hauler, M rooms tester, B Bionic).
//   rw lab 64x21 (lab world): L0 y1..4 x1..62, L1 y6..9 x9..23 (+ sealed nook x26..28), L2 y11..14 x9..62,
//      operator room y11..14 x1..7, L3 y16..19 x9..62, ladder x12 y1..19 through holes (12,5) (12,10) (12,15).
//      D1 dock (10,11); C1 crusher L3 (28,16) one floor up; C2 crusher L0 (26,1) two floors down; C3 crusher L2 (28,11)
//      same row 18 tiles; D2 dock (54,11) + C5 (60,11); T controller (4,11); planters L1; switch SW (20,12).
//   ow lab 34x7 (another asteroid): D4 dock (3,1) with pipe stubs, C4 crusher (14,1).
//   mr lab 84x10 (lab world): corridor y1..3, nine 8x4 rooms y5..8 at x=1+9i.
// Steps:
//   count | recount | opt:<Prop>=<v> | run:<s> | save:<name> | where | refill | dupes
//   find:<rw|mr|ow> | carve:<rw|mr|ow>
//   rw:build | rw:status | rw:deliver | rw:pipe | rw:box | rw:climb | rw:finish | rw:wet | rw:dry | rw:gunk | rw:brown
//   rw:farm1 | rw:farm2 | rw:uproot | rw:switch | rw:follow | rw:opts | rw:show
//   ow:build | ow:side | ow:link | ow:job | ow:starve | ow:cap | ow:follow | ow:offopt | ow:post | ow:local
//   mr:build | mr:rooms | mr:museum | mr:pantry | mr:sub | mr:locker | mr:mud | mr:bath | mr:gym | mr:bay | mr:pw
//   mr:mixed | mr:opts | mr:legend | mr:post | mr:show:<i>
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Database;
using Klei.AI;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class B9Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static string LabFile => Path.Combine(Dir, "b9labs.txt");
        private static string ObjFile => Path.Combine(Dir, "b9obj.txt");
        private static string DupeFile => Path.Combine(Dir, "b9dupes.txt");
        private static string SaveDir => Kit.SaveDir;

        private sealed class Lab { public string name; public int x, y, w, h, world; public int[][] interiors; }

        private static readonly Dictionary<string, Lab> Labs = new Dictionary<string, Lab>
        {
            // Batch 13: only the L2 row of the batch 9 lab (operator room x1..7, row x9..34), 36x6, because no 64x21 place
            // passed the safety checks on ToolkitTest.sav any more. R(x, y) keeps the old L2 coordinates (y 11..14 = lab y 1..4);
            // steps that use the other floors (rw:build, status, climb, follow, power, D2/C1/C2/C5) do not apply: use rw:build2.
            { "rw", new Lab { name = "rw", w = 36, h = 6, interiors = new[] { new[] { 1, 1, 7, 4 }, new[] { 9, 1, 34, 4 } } } },
            { "ow", new Lab { name = "ow", w = 34, h = 7, interiors = new[] { new[] { 1, 1, 32, 5 } } } },
            { "mr", new Lab { name = "mr", w = 84, h = 10, interiors = MrInteriors() } },
        };

        private static int[][] MrInteriors()
        {
            var list = new List<int[]> { new[] { 1, 1, 82, 3 } };
            for (int i = 0; i < 9; i++) list.Add(new[] { 1 + 9 * i, 5, 8 + 9 * i, 8 });
            return list.ToArray();
        }

        private static readonly string[] RoomNames = { "Museum", "Pantry", "Substation", "LockerRoom", "MudRoom", "Bathhouse", "Gym", "ServiceBay", "PrivateWashroom" };

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B9 " + arg, o);
            LoadLabs();
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0])
                {
                    case "count": Count(o); break;
                    case "recount": foreach (var c in Game.Instance.roomProber.rooms.Select(x => x.cavity).ToList()) Game.Instance.roomProber.UpdateRoom(c); Count(o); break;
                    case "opt": SetOpt(p[1], o); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                    case "where": foreach (Lab l in Labs.Values) o.Append("  ").Append(l.name).Append(" origin ").Append(l.x).Append(',').Append(l.y).Append(" world ").Append(l.world).Append('\n'); break;
                    case "refill": Refill(o); break;
                    // Batch 13: no step that teleports or builds runs without its lab (a failed find:rw let dupes and rw:build run at 0,0).
                    case "dupes": if (!r.Require(RW.x != 0, "rw lab found (find:rw)")) break; e = PickDupes(o, r); break;
                    case "find": e = FindLab(Labs[p[1]], o, r); break;
                    case "carve": e = Carve(Labs[p[1]], o, r); break;
                    case "rw": if (!r.Require(RW.x != 0, "rw lab found (find:rw)")) break; Refill(null); e = Rw(p, o, r); break;
                    case "ow": if (!r.Require(OW.x != 0 && RW.x != 0, "ow and rw labs found")) break; e = Ow(p, o, r); break;
                    case "mr": if (p[1] != "diff" && p[1] != "sbdefault" && !r.Require(MR.x != 0, "mr lab found (find:mr)")) break; e = Mr(p, o, r); break;
                    default: o.Append("  unknown step\n"); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        // ================================================================== state

        private static void LoadLabs()
        {
            if (!File.Exists(LabFile)) return;
            foreach (string line in File.ReadAllLines(LabFile))
            {
                string[] t = line.Split(',');
                if (t.Length < 4 || !Labs.TryGetValue(t[0], out Lab l)) continue;
                l.x = int.Parse(t[1]); l.y = int.Parse(t[2]); l.world = int.Parse(t[3]);
            }
        }

        private static void SaveLabs() => File.WriteAllLines(LabFile, Labs.Values.Where(l => l.x != 0).Select(l => l.name + "," + l.x + "," + l.y + "," + l.world).ToArray());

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

        private static Dictionary<string, string> DupeMap()
        {
            var d = new Dictionary<string, string>();
            if (File.Exists(DupeFile)) foreach (string line in File.ReadAllLines(DupeFile)) { int eq = line.IndexOf('='); if (eq > 0) d[line.Substring(0, eq)] = line.Substring(eq + 1); }
            return d;
        }

        private static MinionIdentity Dupe(string role)
        {
            DupeMap().TryGetValue(role, out string name);
            return Kit.Dupes().FirstOrDefault(m => m.GetProperName() == name);
        }

        private static Lab RW => Labs["rw"];
        private static Lab OW => Labs["ow"];
        private static Lab MR => Labs["mr"];

        private static int L(Lab l, int x, int y) => Grid.XYToCell(l.x + x, l.y + y);
        private static int R(int x, int y) => L(RW, x, y - 10);
        private static int M(int x, int y) => L(MR, x, y);
        private static string XY(Lab l, int cell) { Grid.CellToXY(cell, out int x, out int y); return (x - l.x) + "," + (y - l.y); }
        private static string XY(GameObject go) => go == null ? "-" : XY(LabOf(Grid.PosToCell(go)) ?? RW, Grid.PosToCell(go));
        private static Lab LabOf(int cell) => Labs.Values.FirstOrDefault(l => l.x != 0 && InLab(l, cell));
        private static float F(string s) => float.Parse(s, Inv);
        private static string K(float v) => v.ToString("0.###", Inv);
        private static float Now => GameClock.Instance.GetTime();

        private static bool InLab(Lab l, int cell)
        {
            if (!Grid.IsValidCell(cell)) return false;
            Grid.CellToXY(cell, out int x, out int y);
            return Grid.WorldIdx[cell] == l.world && x >= l.x && x < l.x + l.w && y >= l.y && y < l.y + l.h;
        }

        private static bool InArea(Lab l, int cell, int x0, int y0, int x1, int y1)
        {
            Grid.CellToXY(cell, out int x, out int y);
            x -= l.x; y -= l.y;
            return x >= x0 && x <= x1 && y >= y0 && y <= y1;
        }

        // ================================================================== generic helpers

        private static void Count(StringBuilder o)
        {
            var d = new SortedDictionary<string, int>();
            foreach (Room room in Game.Instance.roomProber.rooms)
            {
                string id = room.roomType.Id;
                d[id] = d.TryGetValue(id, out int n) ? n + 1 : 1;
            }
            o.Append("  rooms: ").Append(string.Join(" ", d.Select(kv => kv.Key + "=" + kv.Value))).Append('\n');
            // Which rooms are of a mod type, with their contents (to judge whether existing bases get sensible labels).
            foreach (Room room in Game.Instance.roomProber.rooms.Where(x => x.roomType is MoreRooms.ModRoomType).Take(40))
            {
                o.Append("    ").Append(room.roomType.Id).Append(" world ").Append(Grid.WorldIdx[Grid.XYToCell(room.cavity.minX, room.cavity.minY)]).Append(" at ").Append(room.cavity.minX).Append(',').Append(room.cavity.minY)
                    .Append(" cells=").Append(room.cavity.NumCells).Append(" buildings=").Append(string.Join(",", room.buildings.Where(b => b != null).GroupBy(b => b.PrefabID().Name).Select(g => g.Key + (g.Count() > 1 ? "x" + g.Count() : "")))).Append('\n');
            }
        }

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

        private static object GetOpt(string name) => GravitasToolkit.Core.Options.Instance.GetType().GetProperty(name).GetValue(GravitasToolkit.Core.Options.Instance);

        private static IEnumerator RunFor(float gameSec, int speed = 2)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
            Kit.Unpause();
            yield return Kit.GameSeconds(gameSec, 280f);
            Kit.Pause();
        }

        private static IEnumerator RunUntil(Func<bool> cond, float maxGame, bool[] ok, System.Action each = null)
        {
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            float t0 = Now, deadline = Time.realtimeSinceStartup + 270f;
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
                o.Append("  (placement check for ").Append(id).Append(" at ").Append(XY(LabOf(cell) ?? RW, cell)).Append(": ").Append(why).Append(")\n");
            Tag[] mats = def.DefaultElements().ToArray();
            if (mats.Length > 0 && mats[0] == SimHashes.SolidViscoGel.CreateTag()) mats[0] = SimHashes.Polypropylene.CreateTag();
            GameObject go = def.Build(cell, orient, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            if (o != null) o.Append("  built ").Append(id).Append(go == null ? " FAILED" : " at " + XY(LabOf(cell) ?? RW, cell)).Append('\n');
            return go;
        }

        private static GameObject Ensure(string key, string id, int cell, StringBuilder o)
        {
            GameObject go = Obj(key);
            if (go == null) { go = Build(id, cell, o); Put(key, go); }
            return go;
        }

        private static GameObject Spawn(string id, int cell, Grid.SceneLayer layer = Grid.SceneLayer.Ore)
        {
            GameObject go = GameUtil.KInstantiate(Assets.GetPrefab(new Tag(id)), Grid.CellToPosCBC(cell, layer), layer);
            go.SetActive(true);
            return go;
        }

        private static GameObject SpawnKg(SimHashes el, int cell, float kg) =>
            ElementLoader.FindElementByHash(el).substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);

        private static void Kill(GameObject go)
        {
            if (go == null) return;
            foreach (Storage st in go.GetComponents<Storage>()) foreach (GameObject it in st.items.ToList()) { if (it == null) continue; st.Remove(it); Util.KDestroyGameObject(it); }
            Util.KDestroyGameObject(go);
        }

        private static GameObject At(int cell, int layer = 1) => Grid.Objects[cell, layer];

        private static IEnumerator DragAt(string defId, List<int> cells)
        {
            Kit.Deselect();
            if (ClusterManager.Instance.activeWorldId != Grid.WorldIdx[cells[0]]) { ClusterManager.Instance.SetActiveWorld(Grid.WorldIdx[cells[0]]); yield return Kit.Frames(5); }
            for (int start = 0; start < cells.Count - 1; start += 24)
            {
                List<int> part = cells.Skip(start).Take(25).ToList();
                float minX = part.Min(c => Grid.CellToXY(c).x), maxX = part.Max(c => Grid.CellToXY(c).x);
                float minY = part.Min(c => Grid.CellToXY(c).y), maxY = part.Max(c => Grid.CellToXY(c).y);
                float zoom = Mathf.Max(8f, (maxX - minX + 4) / 2f / (1.78f * 0.6f), (maxY - minY + 4) / 2f / 0.6f);
                CameraController.Instance.SnapTo(new Vector3((minX + maxX) / 2f + 0.5f, (minY + maxY) / 2f + 0.5f, CameraController.Instance.transform.position.z), zoom);
                yield return Kit.Frames(4);
                yield return Kit.DragUtility(defId, part);
            }
        }

        /// <summary>Cells from a to b, x first then y.</summary>
        private static List<int> CellPath(int a, int b)
        {
            Grid.CellToXY(a, out int x, out int y); Grid.CellToXY(b, out int x1, out int y1);
            var list = new List<int> { a };
            while (x != x1) { x += Math.Sign(x1 - x); list.Add(Grid.XYToCell(x, y)); }
            while (y != y1) { y += Math.Sign(y1 - y); list.Add(Grid.XYToCell(x, y)); }
            return list;
        }

        private static IEnumerator Wire(GameObject from, GameObject to)
        {
            int a = Grid.PosToCell(from);
            int b = to.GetComponent<Building>().GetPowerInputCell();
            if (from.GetComponent<Generator>() != null) a = from.GetComponent<Building>().GetPowerOutputCell();
            yield return DragAt("Wire", CellPath(a, b));
        }

        private static string Flags(GameObject go)
        {
            Operational op = go.GetComponent<Operational>();
            if (op == null) return "no Operational";
            return "operational=" + op.IsOperational + " active=" + op.IsActive + (op.IsOperational ? "" : " missing=[" + string.Join(",", op.Flags.Where(kv => !kv.Value).Select(kv => kv.Key.Name)) + "]");
        }

        private static List<string> StatusTips(GameObject go, bool all = false)
        {
            var list = new List<string>();
            KSelectable sel = go == null ? null : go.GetComponent<KSelectable>();
            StatusItemGroup g = sel == null ? null : sel.GetStatusItemGroup();
            if (g == null) return list;
            foreach (StatusItemGroup.Entry e in g)
                if (all || e.item.Id.StartsWith("GravitasToolkit")) list.Add(e.item.Id + ": " + ToolkitProbe.Ui.StripTags(e.GetName()) + " || " + ToolkitProbe.Ui.StripTags(e.item.GetTooltip(e.data)).Replace("\n", " / "));
            return list;
        }

        private static string Status(GameObject go) => string.Join(" | ", Kit.StatusItems(go));

        private static void Fill(AmountInstance a, bool max) { if (a != null) a.SetValue(max ? a.GetMax() : 0f); }

        private static void FillDupe(MinionIdentity m)
        {
            Fill(Db.Get().Amounts.Calories.Lookup(m), true);
            Fill(Db.Get().Amounts.Stamina.Lookup(m), true);
            Fill(Db.Get().Amounts.Bladder.Lookup(m), false);
            Fill(Db.Get().Amounts.Stress.Lookup(m), false);
        }

        private static IEnumerator PutDupe(MinionIdentity m, int cell, StringBuilder o)
        {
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
            Schedule s = ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>());
            if (s != null) for (int b = 0; b < s.GetBlocks().Count; b++) s.SetBlockGroup(b, Db.Get().ScheduleGroups.Worktime);
            yield return Kit.Frames(3);
            if (o != null) o.Append("  ").Append(m.GetProperName()).Append(" at ").Append(XY(m.gameObject)).Append('\n');
        }

        private static void Permit(MinionIdentity m, bool machine, bool hauling, bool farming, bool toggle)
        {
            ChoreConsumer cc = m.GetComponent<ChoreConsumer>();
            var g = Db.Get().ChoreGroups;
            cc.SetPermittedByUser(g.Dig, false);
            cc.SetPermittedByUser(g.Build, false);
            cc.SetPermittedByUser(g.MachineOperating, machine);
            cc.SetPermittedByUser(g.Hauling, hauling);
            cc.SetPermittedByUser(g.Storage, hauling);
            cc.SetPermittedByUser(g.Farming, farming);
            cc.SetPermittedByUser(g.Toggle, toggle);
            cc.SetPermittedByUser(g.Basekeeping, false);
            cc.SetPermittedByUser(g.Research, false);
            cc.SetPermittedByUser(g.Art, false);
            cc.SetPermittedByUser(g.Cook, false);
            cc.SetPermittedByUser(g.Ranching, false);
            cc.SetPermittedByUser(g.LifeSupport, false);
            if (hauling) { cc.SetPersonalPriority(g.Hauling, 5); cc.SetPersonalPriority(g.Storage, 5); }
        }

        private static void Refill(StringBuilder o)
        {
            // Oxygen for the small operator room and the Duplicants' needs.
            if (RW.x != 0)
                for (int y = 11; y <= 14; y++)
                    for (int x = 1; x <= 7; x++)
                    {
                        int c = R(x, y);
                        if (!Grid.Solid[c] && (Grid.Element[c].id != SimHashes.Oxygen || Grid.Mass[c] < 1f)) SimMessages.ReplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.5f, 293f);
                    }
            foreach (string role in new[] { "O", "H", "M", "B" }) { MinionIdentity m = Dupe(role); if (m != null) FillDupe(m); }
            if (o != null) o.Append("  refilled\n");
        }

        private static bool IsStandard(MinionIdentity m) => m != null && Db.Get().Amounts.Calories.Lookup(m) != null && !m.HasTag(GameTags.Minions.Models.Bionic);

        // ================================================================== labs

        private static IEnumerator FindLab(Lab lab, StringBuilder o, Report r)
        {
            // Batch 11a: an origin left in b9labs.txt by an earlier session was reused without any check. Always search.
            lab.x = lab.y = 0; lab.world = 0;
            int w;
            Vector2I c0;
            var std = Kit.Dupes().Where(IsStandard).ToList();
            int home = std.GroupBy(m => m.GetMyWorldId()).OrderByDescending(g => g.Count()).First().Key;
            if (lab.name == "ow")
            {
                WorldContainer homeW = ClusterManager.Instance.GetWorld(RW.x != 0 ? RW.world : home);
                var cands = ClusterManager.Instance.WorldContainers.Where(x => x != null && x.id != homeW.id && x.IsDiscovered && !x.IsModuleInterior && !Labs.Values.Any(l => l != lab && l.x != 0 && l.world == x.id))
                    .OrderBy(x => AxialUtil.GetDistance(x.GetMyWorldLocation(), homeW.GetMyWorldLocation())).ToList();
                o.Append("  other asteroids: ").Append(string.Join(", ", cands.Select(x => x.id + ":" + x.GetProperName() + "@" + AxialUtil.GetDistance(x.GetMyWorldLocation(), homeW.GetMyWorldLocation())))).Append('\n');
                WorldContainer pick = cands.FirstOrDefault(x => AxialUtil.GetDistance(x.GetMyWorldLocation(), homeW.GetMyWorldLocation()) >= 2) ?? cands.FirstOrDefault();
                if (!r.Require(pick != null, "another discovered asteroid")) yield break;
                w = pick.id;
                c0 = new Vector2I((int)((pick.minimumBounds.x + pick.maximumBounds.x) / 2), (int)((pick.minimumBounds.y + pick.maximumBounds.y) / 2));
            }
            else
            {
                w = RW.x != 0 ? RW.world : home;
                MinionIdentity d = std.Where(m => m.GetMyWorldId() == w).OrderBy(m => m.GetProperName()).First();
                c0 = Grid.PosToXY(d.transform.position);
            }
            var worlds = new List<int> { w };
            // Batch 13: the first candidate asteroid had no free place; try the others too (still never the home asteroid).
            if (lab.name == "ow")
            {
                WorldContainer homeW2 = ClusterManager.Instance.GetWorld(RW.x != 0 ? RW.world : home);
                worlds.AddRange(ClusterManager.Instance.WorldContainers.Where(x => x != null && x.id != homeW2.id && x.id != w && x.IsDiscovered && !x.IsModuleInterior && !Labs.Values.Any(l => l != lab && l.x != 0 && l.world == x.id))
                    .OrderBy(x => AxialUtil.GetDistance(x.GetMyWorldLocation(), homeW2.GetMyWorldLocation()) >= 2 ? 0 : 1).ThenBy(x => AxialUtil.GetDistance(x.GetMyWorldLocation(), homeW2.GetMyWorldLocation())).Select(x => x.id));
            }
            if (lab.name != "ow")
                worlds.AddRange(ClusterManager.Instance.WorldContainers.Where(x => x != null && x.id != w && x.IsDiscovered && !x.IsModuleInterior).OrderByDescending(x => x.Width * x.Height).Select(x => x.id));
            foreach (int ww in worlds)
            {
                IEnumerator e = FindOn(lab, ww, ww == w ? c0 : Vector2I.zero, o, r);
                while (e.MoveNext()) yield return e.Current;
                if (lab.x != 0) yield break;
            }
            r.Check(false, lab.name + " lab place found");
        }

        private static IEnumerator FindOn(Lab lab, int w, Vector2I c0, StringBuilder o, Report r)
        {
            WorldContainer wc = ClusterManager.Instance.GetWorld(w);
            if (c0 == Vector2I.zero) c0 = new Vector2I((int)((wc.minimumBounds.x + wc.maximumBounds.x) / 2), (int)((wc.minimumBounds.y + wc.maximumBounds.y) / 2));
            int W = lab.w, H = lab.h;
            int minX = (int)wc.minimumBounds.x + 3, minY = (int)wc.minimumBounds.y + 3, maxX = (int)wc.maximumBounds.x - 3 - W, maxY = (int)wc.maximumBounds.y - 3 - H;
            var list = new List<Vector2I>();
            for (int y = minY; y <= maxY; y += 3)
                for (int x = minX; x <= maxX; x += 3)
                    list.Add(new Vector2I(x, y));
            list.Sort((a, b) => (Math.Abs(a.x + W / 2 - c0.x) + Math.Abs(a.y + H / 2 - c0.y)).CompareTo(Math.Abs(b.x + W / 2 - c0.x) + Math.Abs(b.y + H / 2 - c0.y)));
            int tried = 0;
            foreach (Vector2I c in list)
            {
                if (!Fits(lab, c.x, c.y, w)) continue;
                tried++;
                for (int y = c.y - 3; y < c.y + H + 3; y++)
                    for (int x = c.x - 3; x < c.x + W + 3; x++)
                        if (Grid.IsValidCell(Grid.XYToCell(x, y))) Grid.Reveal(Grid.XYToCell(x, y));
                yield return Kit.Frames(3);
                if (!Fits(lab, c.x, c.y, w)) continue;
                lab.x = c.x; lab.y = c.y; lab.world = w;
                SaveLabs();
                o.Append("  ").Append(lab.name).Append(" lab origin ").Append(lab.x).Append(',').Append(lab.y).Append(" world ").Append(w).Append(" ").Append(wc.GetProperName()).Append(" (").Append(tried).Append(" revealed)\n");
                r.Check(true, lab.name + " lab place found");
                yield break;
            }
        }

        private static bool Fits(Lab lab, int x0, int y0, int w)
        {
            foreach (Lab other in Labs.Values)
                if (other != lab && other.x != 0 && other.world == w && x0 - 3 < other.x + other.w && other.x - 3 < x0 + lab.w && y0 - 3 < other.y + other.h && other.y - 3 < y0 + lab.h) return false;
            // Batch 11a: no heat source, cold mass or deep liquid within 3 cells (batch 10: a lab next to magma killed three Duplicants).
            for (int y = y0 - 3; y < y0 + lab.h + 3; y++)
                for (int x = x0 - 3; x < x0 + lab.w + 3; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell)) return false;
                    if (Grid.Temperature[cell] > 318f || (Grid.Temperature[cell] < 253f && Grid.Mass[cell] > 0.5f)) return false;
                    if (Grid.Element[cell].IsLiquid && Grid.Mass[cell] > 50f) return false;
                }
            for (int y = y0 - 1; y < y0 + lab.h + 1; y++)
                for (int x = x0 - 1; x < x0 + lab.w + 1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != w || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (l != (int)ObjectLayer.Pickupables && Grid.Objects[cell, l] != null) return false;
                }
            return true;
        }

        private static IEnumerator Carve(Lab lab, StringBuilder o, Report r)
        {
            if (lab.x == 0) { r.Check(false, lab.name + " lab has no origin: not carved"); yield break; }
            for (int y = 0; y < lab.h; y++)
                for (int x = 0; x < lab.w; x++)
                    SimMessages.ReplaceAndDisplaceElement(L(lab, x, y), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            foreach (int[] a in lab.interiors)
                for (int y = a[1]; y <= a[3]; y++)
                    for (int x = a[0]; x <= a[2]; x++)
                        SimMessages.ReplaceAndDisplaceElement(L(lab, x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
            for (int y = -3; y < lab.h + 3; y++)
                for (int x = -3; x < lab.w + 3; x++)
                    if (Grid.IsValidCell(L(lab, x, y))) Grid.Reveal(L(lab, x, y));
            int deleted = 0;
            foreach (Pickupable pk in Components.Pickupables.Items.ToList())
            {
                if (pk == null || pk.storage != null || pk.GetComponent<MinionIdentity>() != null) continue;
                if (InLab(lab, Grid.PosToCell(pk))) { Util.KDestroyGameObject(pk.gameObject); deleted++; }
            }
            yield return RunFor(1.5f);
            // Drywall behind every open cell: a lab in a Space zone vents its air otherwise (batch 7).
            BuildingDef wall = Assets.GetBuildingDef("ExteriorWall");
            Tag[] wallMats = wall.DefaultElements().ToArray();
            foreach (int[] a in lab.interiors)
                for (int y = a[1]; y <= a[3]; y++)
                    for (int x = a[0]; x <= a[2]; x++)
                    {
                        if (Grid.Objects[L(lab, x, y), (int)ObjectLayer.Backwall] == null)
                            wall.Build(L(lab, x, y), Orientation.Neutral, null, wallMats, 293.15f, playsound: false, timeBuilt: Now);
                        if (!Grid.Solid[L(lab, x, y)])
                            SimMessages.ReplaceElement(L(lab, x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.5f, 293f);
                    }
            yield return RunFor(1f);
            int[] f = lab.interiors[0];
            o.Append("  deleted ").Append(deleted).Append(" loose objects; air at first interior ").Append(Grid.Element[L(lab, f[0], f[1])].id).Append(' ').Append(K(Grid.Mass[L(lab, f[0], f[1])])).Append(" kg\n");
            r.Check(Grid.Solid[L(lab, 0, 0)] && !Grid.Solid[L(lab, f[0], f[1])], lab.name + " lab carved");
            CameraController.Instance.SnapTo(new Vector3(lab.x + lab.w / 2, lab.y + lab.h / 2, CameraController.Instance.transform.position.z), 22f);
        }

        private static IEnumerator PickDupes(StringBuilder o, Report r)
        {
            var std = Kit.Dupes().Where(IsStandard).OrderBy(m => m.GetMyWorldId() == RW.world ? 0 : 1).ThenBy(m => m.GetProperName()).Take(3).ToList();
            MinionIdentity bionic = Kit.Dupes().Where(m => m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetMyWorldId() == RW.world ? 0 : 1).FirstOrDefault();
            if (!r.Require(std.Count == 3, "three standard Duplicants on the lab world")) yield break;
            var lines = new List<string> { "O=" + std[0].GetProperName(), "H=" + std[1].GetProperName(), "M=" + std[2].GetProperName() };
            if (bionic != null) lines.Add("B=" + bionic.GetProperName());
            File.WriteAllLines(DupeFile, lines.ToArray());
            o.Append("  ").Append(string.Join(" ", lines)).Append('\n');
            r.Check(bionic != null, "a Bionic Duplicant exists");
            yield return PutDupe(Dupe("O"), R(2, 11), o);
            Permit(Dupe("O"), machine: true, hauling: false, farming: false, toggle: false);
            yield return PutDupe(Dupe("H"), R(17, 11), o);
            Permit(Dupe("H"), machine: false, hauling: true, farming: false, toggle: false);
            if (MR.x != 0)
            {
                yield return PutDupe(Dupe("M"), M(2, 1), o);
                Permit(Dupe("M"), false, false, false, false);
                if (bionic != null) { yield return PutDupe(bionic, M(4, 1), o); Permit(bionic, false, false, false, false); }
            }
        }

        // ================================================================== remote work: state

        private static RemoteWorkerDock DockC(string k) => Obj(k)?.GetComponent<RemoteWorkerDock>();
        private static RemoteWorkTerminal Term => Obj("T")?.GetComponent<RemoteWorkTerminal>();

        private static float Mass(Storage s, Tag tag) => s == null ? 0f : s.GetMassAvailable(tag);
        private static float Mass(Storage s, SimHashes el) => s == null ? 0f : s.GetMassAvailable(el);

        private static string DockLine(string k)
        {
            GameObject d = Obj(k);
            if (d == null) return k + ": missing";
            var dock = d.GetComponent<RemoteWorkerDock>();
            var rv = d.GetComponent<RangeVisualizer>();
            RemoteWorkerSM rob = dock.RemoteWorker;
            Storage ds = d.GetComponent<Storage>(), rs = rob == null ? null : rob.GetComponent<Storage>();
            var md = d.GetComponent<ManualDeliveryKG>();
            int machines = 0, plants = 0, switches = 0, other = 0;
            foreach (IRemoteDockWorkTarget t in dock.providers)
            {
                if (t is RemoteWork.WorkTarget wt) { if (wt.Kind == RemoteWork.TargetKind.Switch) switches++; else plants++; }
                else if (t is Component) machines++; else other++;
            }
            return k + " \"" + d.GetProperName() + "\" @" + XY(d) + " providers m=" + machines + " p=" + plants + " s=" + switches
                + " [" + string.Join(",", dock.providers.Where(x => !(x is RemoteWork.WorkTarget)).Select(x => (x as Component)?.gameObject.GetProperName() + "@" + XY((x as Component)?.gameObject))) + "]"
                + " range x" + rv.RangeMin.x + ".." + rv.RangeMax.x + " y" + rv.RangeMin.y + ".." + rv.RangeMax.y + " los=" + rv.TestLineOfSight
                + " robot=" + (rob == null ? "none" : "@" + XY(rob.gameObject) + " nav=" + rob.GetComponent<Navigator>().NavGridName + "/" + rob.GetComponent<Navigator>().CurrentNavType + " docked=" + rob.Docked + " ctl=" + rob.ActivelyControlled + " oil=" + K(Mass(rs, GameTags.LubricatingOil)) + " gunk=" + K(Mass(rs, SimHashes.LiquidGunk)) + " J=" + K(rob.GetComponent<RemoteWorkerCapacitor>()?.Charge ?? -1))
                + " dock oil=" + K(Mass(ds, GameTags.LubricatingOil)) + " gunk=" + K(Mass(ds, SimHashes.LiquidGunk)) + " delivery=" + (md == null ? "none" : md.capacity + "kg paused=" + md.IsPaused)
                + " " + Flags(d) + " W=" + K(d.GetComponent<EnergyConsumer>().WattsUsed) + " terminal=" + (dock.terminal == null ? "-" : dock.terminal.name);
        }

        private static string TermLine(string k)
        {
            GameObject t = Obj(k);
            if (t == null) return k + ": missing";
            var term = t.GetComponent<RemoteWorkTerminal>();
            var link = t.GetComponent<RemoteWork.TerminalLink>();
            var md = t.GetComponent<ManualDeliveryKG>();
            return k + " @" + XY(t) + " dock=" + (term.CurrentDock == null ? "none" : term.CurrentDock.GetProperName() + "(w" + term.CurrentDock.GetMyWorldId() + ")") + " home=" + (link?.Home == null ? "none" : link.Home.GetProperName())
                + " offworld=" + link?.offWorld + " hexes=" + link?.Hexes + " canStart=" + link?.CanStartJob + " worker=" + (term.worker == null ? "-" : term.worker.name) + " " + Flags(t)
                + " W=" + K(t.GetComponent<EnergyConsumer>().WattsUsed) + " databanks=" + K(t.GetComponent<Storage>().GetAmountAvailable(DatabankHelper.TAG)) + " delivery cap=" + (md == null ? "-" : K(md.capacity) + "/refill " + K(md.refillMass));
        }

        private static void Queue(ComplexFabricator fab, int n)
        {
            ComplexRecipe rc = CrushRecipe(fab);
            fab.SetRecipeQueueCount(rc, n);
            float need = rc.ingredients[0].amount * Math.Max(n, 1) - fab.inStorage.GetAmountAvailable(SimHashes.SandStone.CreateTag());
            if (need > 0f) fab.inStorage.Store(SpawnKg(SimHashes.SandStone, Grid.PosToCell(fab), need), true);
        }

        private static ComplexRecipe CrushRecipe(ComplexFabricator fab) =>
            fab.GetRecipes().First(rc => rc.ingredients.Length == 1 && rc.ingredients[0].material == SimHashes.SandStone.CreateTag());

        private static void PutStore(Storage st, SimHashes el, float kg)
        {
            st.Store(ElementLoader.FindElementByHash(el).substance.SpawnResource(st.transform.position, kg, 293f, byte.MaxValue, 0, prevent_merge: true), true);
        }

        private static void SetDatabanks(GameObject t, float units)
        {
            Storage st = t.GetComponent<Storage>();
            float have = st.GetAmountAvailable(DatabankHelper.TAG);
            if (have > units) st.ConsumeIgnoringDisease(DatabankHelper.TAG, have - units);
            else if (units > have)
            {
                GameObject bank = Spawn(DatabankHelper.ID, Grid.PosToCell(t));
                bank.GetComponent<PrimaryElement>().Units = units - have;
                st.Store(bank, true);
            }
        }

        private static List<Pickupable> Loose(Lab lab, int x0, int y0, int x1, int y1)
        {
            var list = new List<Pickupable>();
            foreach (Pickupable pk in Components.Pickupables.Items)
            {
                if (pk == null || pk.storage != null || pk.GetComponent<MinionIdentity>() != null || pk.GetComponent<RemoteWorkerSM>() != null) continue;
                int cell = Grid.PosToCell(pk);
                if (InLab(lab, cell) && InArea(lab, cell, x0, y0, x1, y1)) list.Add(pk);
            }
            return list;
        }

        private static float LooseGunk(Lab lab) => Loose(lab, 0, 0, lab.w, lab.h).Where(p => p.PrimaryElement.ElementID == SimHashes.LiquidGunk).Sum(p => p.PrimaryElement.Mass);

        /// <summary>One job at a fabricator, followed to the end, with everything measured along the way.</summary>
        private sealed class JobStats
        {
            public bool done, worked; public float time, maxDx, maxDy, ctlSec, billSec, dockW, termW, dockWIdle = -1, termWIdle = -1, oil0, oil1, gunk0, gunk1, banks0, banks1, xp0, xp1;
            public float firstWork = -1, back = -1;
            public string op, robotChores = "", navs = "", links = "";
            public bool termActive, dockActive, stuckLost;
        }

        private static float OilTotal(RemoteWorkerDock d) => Mass(d.GetComponent<Storage>(), GameTags.LubricatingOil) + (d.RemoteWorker == null ? 0f : Mass(d.RemoteWorker.GetComponent<Storage>(), GameTags.LubricatingOil));
        private static float GunkTotal(RemoteWorkerDock d, Lab lab) => Mass(d.GetComponent<Storage>(), SimHashes.LiquidGunk) + (d.RemoteWorker == null ? 0f : Mass(d.RemoteWorker.GetComponent<Storage>(), SimHashes.LiquidGunk)) + LooseGunk(lab);

        private static IEnumerator Job(string fabKey, string dockKey, Lab lab, int n, float max, JobStats s, StringBuilder o, Func<bool> extraStop = null, System.Action<JobStats> each = null)
        {
            GameObject c = Obj(fabKey);
            var fab = c.GetComponent<ComplexFabricator>();
            ComplexRecipe rc = CrushRecipe(fab);
            RemoteWorkerDock dock = DockC(dockKey);
            RemoteWorkTerminal term = Term;
            MinionIdentity op = Dupe("O");
            var resume = op.GetComponent<MinionResume>();
            s.xp0 = resume.TotalExperienceGained;
            s.banks0 = Obj("T").GetComponent<Storage>().GetAmountAvailable(DatabankHelper.TAG);
            s.oil0 = OilTotal(dock); s.gunk0 = GunkTotal(dock, lab);
            s.dockWIdle = Obj(dockKey).GetComponent<EnergyConsumer>().WattsUsed; s.termWIdle = Obj("T").GetComponent<EnergyConsumer>().WattsUsed;
            Queue(fab, n);
            float t0 = Now, last = Now;
            var navSet = new HashSet<string>(); var choreSet = new HashSet<string>();
            RemoteWorkerDock lastDock = term.CurrentDock;
            bool[] ok = new bool[1];
            var link = Obj("T").GetComponent<RemoteWork.TerminalLink>();
            yield return RunUntil(() => (s.worked && fab.GetRecipeQueueCount(rc) == 0 && !dock.RemoteWorker.ActivelyWorking && term.worker == null && dock.RemoteWorker.Docked) || (extraStop != null && extraStop()), max, ok, () =>
            {
                float dt = Now - last; last = Now;
                RemoteWorkerSM rob = dock.RemoteWorker;
                if (rob == null) return;
                if (rob.ActivelyWorking) { s.worked = true; if (s.firstWork < 0) s.firstWork = Now - t0; string ch = rob.GetComponent<ChoreDriver>()?.GetCurrentChore()?.choreType.Id; if (ch != null) choreSet.Add(ch); }
                if (rob.ActivelyControlled) s.ctlSec += dt;
                if (link.JobRunning(term.CurrentDock)) s.billSec += dt;
                s.maxDx = Mathf.Max(s.maxDx, Mathf.Abs(rob.transform.position.x - dock.transform.position.x));
                s.maxDy = Mathf.Max(s.maxDy, Mathf.Abs(rob.transform.position.y - dock.transform.position.y));
                navSet.Add(rob.GetComponent<Navigator>().CurrentNavType.ToString());
                if (rob.smi.GetCurrentState()?.name?.Contains("lost") == true) s.stuckLost = true;
                s.dockW = Mathf.Max(s.dockW, dock.GetComponent<EnergyConsumer>().WattsUsed);
                s.dockActive |= dock.GetComponent<Operational>().IsActive;
                s.termW = Mathf.Max(s.termW, term.GetComponent<EnergyConsumer>().WattsUsed);
                s.termActive |= term.GetComponent<Operational>().IsActive;
                if (term.worker != null) s.op = term.worker.name;
                if (term.CurrentDock != lastDock) { s.links += " t=" + K(Now - t0) + "->" + (term.CurrentDock == null ? "none" : term.CurrentDock.GetProperName()); lastDock = term.CurrentDock; }
                each?.Invoke(s);
            });
            s.done = ok[0]; s.time = Now - t0;
            s.oil1 = OilTotal(dock); s.gunk1 = GunkTotal(dock, lab);
            s.banks1 = Obj("T").GetComponent<Storage>().GetAmountAvailable(DatabankHelper.TAG);
            s.xp1 = resume.TotalExperienceGained;
            s.navs = string.Join(",", navSet.ToArray()); s.robotChores = string.Join(",", choreSet.ToArray());
            o.Append("  job ").Append(fabKey).Append(" x").Append(n).Append(" via ").Append(dockKey).Append(": done=").Append(s.done).Append(" in ").Append(K(s.time)).Append(" game s (robot first working at ").Append(K(s.firstWork)).Append(" s); operator ").Append(s.op)
                .Append("; robot chores ").Append(s.robotChores).Append("; nav ").Append(s.navs).Append("; max dx ").Append(K(s.maxDx)).Append(" dy ").Append(K(s.maxDy)).Append(" lost=").Append(s.stuckLost).Append('\n');
            o.Append("    power: dock idle ").Append(K(s.dockWIdle)).Append(" W, max ").Append(K(s.dockW)).Append(" W (active ").Append(s.dockActive).Append("); controller idle ").Append(K(s.termWIdle)).Append(" W, max ").Append(K(s.termW)).Append(" W (active ").Append(s.termActive).Append(")\n");
            o.Append("    controlled ").Append(K(s.ctlSec)).Append(" s, billed ").Append(K(s.billSec)).Append(" s; oil ").Append(K(s.oil0)).Append(" -> ").Append(K(s.oil1)).Append(" (-").Append(K(s.oil0 - s.oil1)).Append(" kg = ").Append(K(s.ctlSec > 0 ? (s.oil0 - s.oil1) / s.ctlSec * 600f : 0)).Append(" kg per controlled cycle); gunk ")
                .Append(K(s.gunk0)).Append(" -> ").Append(K(s.gunk1)).Append(" (+").Append(K(s.gunk1 - s.gunk0)).Append("); databanks ").Append(K(s.banks0)).Append(" -> ").Append(K(s.banks1)).Append(" (-").Append(K(s.banks0 - s.banks1)).Append(" = ").Append(K(s.billSec > 0 ? (s.banks0 - s.banks1) / s.billSec * 600f : 0)).Append(" per billed cycle); operator XP ").Append(K(s.xp0)).Append(" -> ").Append(K(s.xp1)).Append('\n');
            if (s.links.Length > 0) o.Append("    controller links:").Append(s.links).Append('\n');
        }

        private static void FeedPipes(string k)
        {
            GameObject d = Obj(k);
            if (d == null) return;
            var flow = Game.Instance.liquidConduitFlow;
            int inCell = d.GetComponent<Building>().GetUtilityInputCell();
            if (Grid.Objects[inCell, (int)ObjectLayer.LiquidConduit] != null && flow.GetContents(inCell).mass < 5f) flow.AddElement(inCell, SimHashes.CrudeOil, 10f, 293f, byte.MaxValue, 0);
            int outCell = d.GetComponent<Building>().GetUtilityOutputCell();
            if (Grid.Objects[outCell, (int)ObjectLayer.LiquidConduit] != null && flow.GetContents(outCell).mass > 0f) flow.RemoveElement(outCell, flow.GetContents(outCell).mass);
        }

        // ================================================================== remote work: steps

        private static IEnumerator Rw(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "build":
                {
                    GravitasToolkit.Core.Feature f = Kit.Feature("RemoteWork");
                    r.Check(f != null && f.Active && !f.Broken, "RemoteWork active");
                    o.Append("  parts broken: reach=").Append(RemoteWork.reachBroken).Append(" upkeep=").Append(RemoteWork.upkeepBroken).Append(" power=").Append(RemoteWork.powerBroken).Append(" offworld=").Append(RemoteWork.offWorldBroken).Append(" targets=").Append(RemoteWork.targetsBroken)
                        .Append("; BoxReach=").Append(RemoteWork.BoxReach).Append(" boxNavState=").Append(RemoteWork.boxNavState).Append("; options oil/cycle=").Append(GetOpt("RemoteWorkOilPerCycle")).Append(" base=").Append(GetOpt("RemoteWorkDatabankBase")).Append(" perHex=").Append(GetOpt("RemoteWorkDatabankPerHex")).Append('\n');
                    // The climbing animations are missing in this game version (row reach only): no ladder; close the floor holes so the robot's row is unbroken.
                    for (int y = 1; y <= 19; y++) if (At(R(12, y)) != null && At(R(12, y)).PrefabID().Name == "Ladder") Kill(At(R(12, y)));
                    foreach (int y in new[] { 5, 10, 15 }) SimMessages.ReplaceAndDisplaceElement(R(12, y), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                    Ensure("GT", "DevGenerator", R(1, 11), o);
                    Ensure("T", "RemoteWorkTerminal", R(4, 11), o);
                    Ensure("GD1", "DevGenerator", R(9, 13), o);
                    Ensure("D1", "RemoteWorkerDock", R(10, 11), o);
                    Ensure("C1", "RockCrusher", R(28, 16), o); Ensure("G1", "DevGenerator", R(33, 16), o);
                    Ensure("C2", "RockCrusher", R(26, 1), o); Ensure("G2", "DevGenerator", R(31, 1), o);
                    Ensure("C3", "RockCrusher", R(28, 11), o); Ensure("G3", "DevGenerator", R(33, 11), o);
                    Ensure("D2", "RemoteWorkerDock", R(54, 11), o); Ensure("GD2", "DevGenerator", R(52, 13), o);
                    Ensure("C5", "RockCrusher", R(60, 11), o); Ensure("G5", "DevGenerator", R(57, 14), o);
                    Ensure("SW", "Switch", R(20, 12), o);
                    yield return Kit.Frames(5);
                    yield return Wire(Obj("GT"), Obj("T"));
                    yield return Wire(Obj("GD1"), Obj("D1"));
                    foreach (string k in new[] { "1", "2", "3", "5" }) yield return Wire(Obj("G" + k), Obj("C" + k));
                    yield return Wire(Obj("GD2"), Obj("D2"));
                    foreach (string k in new[] { "D1", "D2" }) Obj(k).GetComponent<Storage>().Store(SpawnKg(SimHashes.Steel, Grid.PosToCell(Obj(k)), 200f), true);
                    PutStore(Obj("D2").GetComponent<Storage>(), SimHashes.CrudeOil, 40f);
                    SetDatabanks(Obj("T"), 10f);
                    foreach (string k in new[] { "C1", "C2", "C3", "C5" }) Queue(Obj(k).GetComponent<ComplexFabricator>(), 0);
                    Term.FutureDock = DockC("D1");
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => DockC("D1").RemoteWorker != null && DockC("D2").RemoteWorker != null, 20f, ok);
                    yield return RunFor(4f);
                    foreach (string k in new[] { "D1", "D2" }) o.Append("  ").Append(DockLine(k)).Append('\n');
                    o.Append("  ").Append(TermLine("T")).Append('\n');
                    o.Append("  dock def heat: SelfHeat ").Append(Assets.GetBuildingDef("RemoteWorkerDock").SelfHeatKilowattsWhenActive).Append(" kW exhaust ").Append(Assets.GetBuildingDef("RemoteWorkerDock").ExhaustKilowattsWhenActive)
                        .Append("; controller SelfHeat ").Append(Assets.GetBuildingDef("RemoteWorkTerminal").SelfHeatKilowattsWhenActive).Append(" kW exhaust ").Append(Assets.GetBuildingDef("RemoteWorkTerminal").ExhaustKilowattsWhenActive).Append('\n');
                    r.Check(ok[0], "both docks made their Remote Worker");
                    r.Check(Obj("D1").GetComponent<Operational>().IsOperational, "dock without any pipe is operational", Flags(Obj("D1")));
                    r.Check(Obj("T").GetComponent<Operational>().IsOperational, "controller operational");
                    break;
                }
                case "status":
                {
                    foreach (string k in new[] { "D1", "D2" }) { o.Append("  ").Append(DockLine(k)).Append('\n'); foreach (string s in StatusTips(Obj(k))) o.Append("    ").Append(s).Append('\n'); }
                    o.Append("  ").Append(TermLine("T")).Append('\n');
                    foreach (string s in StatusTips(Obj("T"))) o.Append("    ").Append(s).Append('\n');
                    var dock = DockC("D1");
                    foreach (string k in new[] { "C1", "C2", "C3", "C5" })
                    {
                        GameObject c = Obj(k);
                        var t = c.GetComponent<IRemoteDockWorkTarget>();
                        bool listed = dock.providers.Contains(t);
                        bool reach = RemoteWork.Reachable(dock, t);
                        o.Append("  ").Append(k).Append(" @").Append(XY(c)).Append(" work cell ").Append(XY(RW, t.Approachable.GetCell())).Append(" listed by D1=").Append(listed).Append(" reachable=").Append(reach).Append('\n');
                    }
                    r.Check(dock.providers.Contains(Obj("C1").GetComponent<IRemoteDockWorkTarget>()) && dock.providers.Contains(Obj("C2").GetComponent<IRemoteDockWorkTarget>()) && dock.providers.Contains(Obj("C3").GetComponent<IRemoteDockWorkTarget>()), "D1 lists the crushers one floor up, two floors down and 18 tiles along its row");
                    r.Check(!dock.providers.Contains(Obj("C5").GetComponent<IRemoteDockWorkTarget>()), "D1 does not list C5 (32 tiles away)");
                    break;
                }
                case "show":
                {
                    // Dock selected: its range display; camera on the lab.
                    GameObject d = Obj("D1");
                    if (ClusterManager.Instance.activeWorldId != RW.world) ClusterManager.Instance.SetActiveWorld(RW.world);
                    Kit.Select(d);
                    CameraController.Instance.SnapTo(new Vector3(RW.x + 22, RW.y + 10.5f, CameraController.Instance.transform.position.z), 15f);
                    yield return Kit.Frames(10);
                    o.Append("  dock screen point ").Append(Kit.ScreenOf(d.transform.position)).Append('\n');
                    break;
                }
                case "deliver":
                {
                    // Dock with no oil and no pipe: an errand brings bottles of Crude Oil and Phyto Oil.
                    GameObject d = Obj("D1");
                    Storage st = d.GetComponent<Storage>();
                    float had = Mass(st, GameTags.LubricatingOil);
                    if (had > 0f) st.ConsumeIgnoringDisease(GameTags.LubricatingOil, had);
                    SpawnKg(SimHashes.CrudeOil, R(14, 11), 30f);
                    SpawnKg(SimHashes.PhytoOil, R(15, 11), 30f);
                    var md = d.GetComponent<ManualDeliveryKG>();
                    o.Append("  before: ").Append(DockLine("D1")).Append('\n');
                    yield return PutDupe(Dupe("H"), R(17, 11), o);
                    bool[] ok = new bool[1];
                    float t0 = Now;
                    var seen = new HashSet<string>();
                    yield return RunUntil(() => OilTotal(DockC("D1")) >= 45f, 200f, ok, () =>
                    {
                        foreach (GameObject it in st.items) if (it != null) seen.Add(it.PrefabID().Name);
                        var ch = Dupe("H").GetComponent<ChoreDriver>().GetCurrentChore(); if (ch != null) seen.Add("H:" + ch.choreType.Id);
                    });
                    o.Append("  after ").Append(K(Now - t0)).Append(" s: ").Append(DockLine("D1")).Append("; seen ").Append(string.Join(",", seen.ToArray())).Append('\n');
                    o.Append("  loose oil left: ").Append(string.Join(", ", Loose(RW, 0, 0, 63, 20).Where(x => x.PrimaryElement.Element.HasTag(GameTags.LubricatingOil)).Select(x => x.PrimaryElement.ElementID + " " + K(x.PrimaryElement.Mass)))).Append('\n');
                    r.Check(ok[0], "oil delivered by hand to a pipeless dock (dock + robot >= 45 kg)", K(OilTotal(DockC("D1"))) + " kg");
                    r.Check(Mass(st, SimHashes.CrudeOil) > 0f && Mass(st, SimHashes.PhytoOil) > 0f, "both Crude Oil and Phyto Oil accepted", "crude " + K(Mass(st, SimHashes.CrudeOil)) + " phyto " + K(Mass(st, SimHashes.PhytoOil)));
                    r.Check(md.capacity == 50f, "request capacity 50 kg", K(md.capacity));
                    break;
                }
                case "pipe":
                {
                    GameObject d = Obj("D1");
                    var md = d.GetComponent<ManualDeliveryKG>();
                    int inCell = d.GetComponent<Building>().GetUtilityInputCell();
                    yield return DragAt("LiquidConduit", new List<int> { inCell, Grid.CellRight(inCell) });
                    yield return RunFor(2f);
                    o.Append("  oil pipe connected: paused=").Append(md.IsPaused).Append(' ').Append(Flags(d)).Append('\n');
                    r.Check(md.IsPaused, "connecting an oil pipe pauses the bottle request");
                    foreach (int c in new[] { inCell, Grid.CellRight(inCell) }) Kill(Grid.Objects[c, (int)ObjectLayer.LiquidConduit]);
                    yield return RunFor(2f);
                    o.Append("  pipe removed: paused=").Append(md.IsPaused).Append(' ').Append(Flags(d)).Append('\n');
                    r.Check(!md.IsPaused && d.GetComponent<Operational>().IsOperational, "pipe removed: request resumes, dock operational");
                    break;
                }
                case "box":
                {
                    // One floor up (C1) then two floors down (C2), robot on ladders.
                    foreach (string k in new[] { "C1", "C2" })
                    {
                        var s = new JobStats();
                        yield return Job(k, "D1", RW, 1, 200f, s, o);
                        r.Check(s.done && s.worked && s.op == Dupe("O").name, k + ": job done by the Remote Worker with the operator at the controller");
                        r.Check(s.navs.Contains("Ladder") && s.maxDy >= 4.5f, k + ": robot climbed (ladder seen, dy " + K(s.maxDy) + ")");
                        r.Check(!s.stuckLost, k + ": robot never lost");
                    }
                    break;
                }
                case "ladder":
                {
                    // Batch 10: the climbing grid works again; open the floor holes and build the ladder x12 y1..19.
                    foreach (int y in new[] { 5, 10, 15 }) SimMessages.ReplaceAndDisplaceElement(R(12, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                    yield return RunFor(1f);
                    for (int y = 1; y <= 19; y++) if (At(R(12, y)) == null) Build("Ladder", R(12, y), null);
                    yield return RunFor(3f);
                    o.Append("  ladder cells: ").Append(Enumerable.Range(1, 19).Count(y => At(R(12, y)) != null && At(R(12, y)).PrefabID().Name == "Ladder")).Append("/19\n");
                    break;
                }
                case "climb":
                {
                    // Runs until the robot is mid-ladder with a job at C1, then pauses with the camera on it (screenshot from outside).
                    var dock = DockC("D1");
                    Queue(Obj("C1").GetComponent<ComplexFabricator>(), 1);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => dock.RemoteWorker.GetComponent<Navigator>().CurrentNavType == NavType.Ladder && dock.RemoteWorker.transform.position.y > dock.transform.position.y + 2f, 120f, ok);
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(dock.RemoteWorker.transform.position + new Vector3(0, 0.5f, 0), 6f);
                    yield return Kit.Frames(6);
                    o.Append("  mid-ladder=").Append(ok[0]).Append(' ').Append(DockLine("D1")).Append(" screen ").Append(Kit.ScreenOf(dock.RemoteWorker.transform.position)).Append('\n');
                    break;
                }
                case "offtop":
                case "offbot":
                {
                    // Batch 11a: run a job one floor up (offtop, C1) or two floors down (offbot, C2) until the robot steps off the
                    // ladder at the far end, then pause with the camera on it for a screenshot.
                    if (RW.x == 0) { r.Check(false, "rw lab origin known"); yield break; }
                    var dock = DockC("D1");
                    if (!r.Require(dock != null && dock.RemoteWorker != null, "D1 and its robot")) yield break;
                    bool top = p[1] == "offtop";
                    Queue(Obj(top ? "C1" : "C2").GetComponent<ComplexFabricator>(), 1);
                    Navigator nav = dock.RemoteWorker.GetComponent<Navigator>();
                    NavType last = nav.CurrentNavType;
                    bool[] ok = new bool[1];
                    float dy0 = dock.transform.position.y;
                    yield return RunUntil(() =>
                    {
                        NavType now = nav.CurrentNavType;
                        float dy = nav.transform.position.y - dy0;
                        bool hit = last == NavType.Ladder && now == NavType.Floor && (top ? dy > 3f : dy < -3f);
                        last = now;
                        return hit;
                    }, 150f, ok);
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(nav.transform.position + new Vector3(0, 0.5f, 0), 6f);
                    yield return Kit.Frames(6);
                    o.Append("  stepped off at the ").Append(top ? "top" : "bottom").Append('=').Append(ok[0]).Append(' ').Append(DockLine("D1")).Append(" screen ").Append(Kit.ScreenOf(nav.transform.position)).Append('\n');
                    r.Check(ok[0], "robot steps off the ladder at the " + (top ? "top" : "bottom"));
                    break;
                }
                case "climb2":
                {
                    // Short advance for a second mid-climb frame.
                    SpeedControlScreen.Instance.SetSpeed(0); Kit.Unpause();
                    yield return Kit.RealSeconds(0.35f);
                    Kit.Pause();
                    var dock = DockC("D1");
                    CameraController.Instance.SnapTo(dock.RemoteWorker.transform.position + new Vector3(0, 0.5f, 0), 6f);
                    yield return Kit.Frames(4);
                    o.Append("  ").Append(DockLine("D1")).Append('\n');
                    break;
                }
                case "finish":
                {
                    var dock = DockC("D1");
                    var fab = Obj("C1").GetComponent<ComplexFabricator>();
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => fab.GetRecipeQueueCount(CrushRecipe(fab)) == 0 && Term.worker == null && dock.RemoteWorker.Docked, 200f, ok);
                    o.Append("  finished=").Append(ok[0]).Append(' ').Append(DockLine("D1")).Append('\n');
                    break;
                }
                case "wet":
                {
                    var s = new JobStats();
                    yield return Job("C3", "D1", RW, 1, 200f, s, o);
                    File.WriteAllText(Path.Combine(Dir, "b9wet.txt"), K(s.time - s.firstWork));
                    r.Check(s.done && s.worked, "C3 (same row, 18 tiles) job done");
                    r.Check(s.banks0 == s.banks1, "same-asteroid control consumed no databanks");
                    r.Check(s.dockWIdle == 0f && s.termWIdle == 0f && Mathf.Abs(s.dockW - 120f) < 1f && Mathf.Abs(s.termW - 120f) < 1f, "dock and controller 0 W idle, 120 W during the job");
                    r.Check(Mathf.Abs((s.gunk1 - s.gunk0) - (s.oil0 - s.oil1)) < 0.01f, "gunk made equals oil consumed", K(s.gunk1 - s.gunk0) + " vs " + K(s.oil0 - s.oil1));
                    break;
                }
                case "dry":
                {
                    var dock = DockC("D1");
                    Storage ds = dock.GetComponent<Storage>(), rs = dock.RemoteWorker.GetComponent<Storage>();
                    foreach (Pickupable pk in Loose(RW, 0, 0, 63, 20).Where(x => x.PrimaryElement.Element.HasTag(GameTags.LubricatingOil))) Util.KDestroyGameObject(pk.gameObject);
                    float saved = Mass(ds, GameTags.LubricatingOil);
                    ds.ConsumeIgnoringDisease(GameTags.LubricatingOil, Mass(ds, GameTags.LubricatingOil));
                    rs.ConsumeIgnoringDisease(GameTags.LubricatingOil, Mass(rs, GameTags.LubricatingOil));
                    yield return RunFor(2f);
                    o.Append("  dry: ").Append(DockLine("D1")).Append('\n');
                    o.Append("  robot status: ").Append(string.Join(" | ", StatusTips(dock.RemoteWorker.gameObject))).Append("\n  dock status: ").Append(string.Join(" | ", StatusTips(Obj("D1")))).Append('\n');
                    r.Check(StatusTips(dock.RemoteWorker.gameObject).Any(x => x.Contains("No lubricant: works at 50% speed")), "robot status 'No lubricant: works at 50% speed'");
                    float rg0 = Mass(rs, SimHashes.LiquidGunk), dg0 = Mass(ds, SimHashes.LiquidGunk), lg0 = LooseGunk(RW);
                    bool gunkChanged = false;
                    var s = new JobStats();
                    yield return Job("C3", "D1", RW, 1, 280f, s, o, null, _ => { if (Mass(rs, SimHashes.LiquidGunk) != rg0 || Mass(ds, SimHashes.LiquidGunk) != dg0 || LooseGunk(RW) != lg0) gunkChanged = true; });
                    float wet = File.Exists(Path.Combine(Dir, "b9wet.txt")) ? F(File.ReadAllText(Path.Combine(Dir, "b9wet.txt"))) : -1f;
                    o.Append("  work time (first work -> end): dry ").Append(K(s.time - s.firstWork)).Append(" s vs wet ").Append(K(wet)).Append(" s; ratio ").Append(K(wet > 0 ? (s.time - s.firstWork) / wet : 0)).Append('\n');
                    o.Append("  gunk robot ").Append(K(rg0)).Append("->").Append(K(Mass(rs, SimHashes.LiquidGunk))).Append(" dock ").Append(K(dg0)).Append("->").Append(K(Mass(ds, SimHashes.LiquidGunk))).Append(" loose ").Append(K(lg0)).Append("->").Append(K(LooseGunk(RW))).Append(" changed=").Append(gunkChanged).Append('\n');
                    r.Check(s.done, "dry robot still finishes the job");
                    r.Check(!gunkChanged, "dry: gunk in robot and dock constant, no gunk bottle dropped");
                    PutStore(ds, SimHashes.CrudeOil, Math.Max(saved, 30f));
                    break;
                }
                case "gunk":
                {
                    var dock = DockC("D1");
                    Storage ds = dock.GetComponent<Storage>();
                    float oilOpt = Convert.ToSingle(GetOpt("RemoteWorkOilPerCycle"));
                    SetOpt("RemoteWorkOilPerCycle=20", o);
                    float g = Mass(ds, SimHashes.LiquidGunk);
                    if (g < 19.2f) PutStore(ds, SimHashes.LiquidGunk, 19.2f - g);
                    float loose0 = LooseGunk(RW);
                    var s = new JobStats();
                    yield return Job("C3", "D1", RW, 1, 200f, s, o);
                    yield return RunFor(8f);
                    var bottles = Loose(RW, 0, 0, 63, 20).Where(x => x.PrimaryElement.ElementID == SimHashes.LiquidGunk).ToList();
                    o.Append("  gunk bottles: ").Append(string.Join(", ", bottles.Select(x => K(x.PrimaryElement.Mass) + "kg@" + XY(x.gameObject)))).Append("; dock gunk now ").Append(K(Mass(ds, SimHashes.LiquidGunk))).Append('\n');
                    r.Check(bottles.Count > 0 && LooseGunk(RW) - loose0 >= 20f && bottles.Any(b => Grid.PosToCell(b) == Grid.PosToCell(dock)), "gunk dropped as a bottle at the dock at >= 20 kg");
                    SetOpt("RemoteWorkOilPerCycle=" + oilOpt.ToString(Inv), o);
                    foreach (var b in bottles) Util.KDestroyGameObject(b.gameObject);
                    break;
                }
                case "brown":
                {
                    var dock = DockC("D1");
                    var fab = Obj("C3").GetComponent<ComplexFabricator>();
                    Queue(fab, 2);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => dock.RemoteWorker.ActivelyWorking && Term.worker != null, 120f, ok);
                    o.Append("  working: ").Append(DockLine("D1")).Append('\n');
                    int cell = Obj("D1").GetComponent<Building>().GetPowerInputCell();
                    GameObject wire = Grid.Objects[cell, (int)ObjectLayer.Wire];
                    Kill(wire);
                    float t0 = Now;
                    float tEnd = -1, tWorker = -1;
                    yield return RunUntil(() => dock.RemoteWorker.Docked && Term.worker == null && dock.terminal == null, 90f, ok, () =>
                    {
                        if (tEnd < 0 && dock.terminal == null) tEnd = Now - t0;
                        if (tWorker < 0 && Term.worker == null) tWorker = Now - t0;
                    });
                    o.Append("  wire cut: job released after ").Append(K(tEnd)).Append(" s, operator up after ").Append(K(tWorker)).Append(" s, robot home after ").Append(K(Now - t0)).Append(" s ok=").Append(ok[0]).Append("; ").Append(DockLine("D1")).Append("; queue left ").Append(fab.GetRecipeQueueCount(CrushRecipe(fab))).Append('\n');
                    o.Append("  operator: ").Append(Dupe("O").GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id ?? "-").Append(" @").Append(XY(Dupe("O").gameObject)).Append('\n');
                    r.Check(tEnd >= 0 && tEnd <= 2.5f, "job ends within ~1-2 s of the brownout", K(tEnd));
                    r.Check(ok[0], "robot back in its dock, operator free");
                    Queue(fab, 0);
                    yield return DragAt("Wire", new List<int> { Grid.CellAbove(cell), cell });
                    yield return RunFor(2f);
                    r.Check(Obj("D1").GetComponent<Operational>().IsOperational, "dock powered again after rewiring", Flags(Obj("D1")));
                    break;
                }
                case "farm1":
                {
                    // Planters at L1 x14,16,18 (ripe, marked), x20 (unripe, for uproot), sealed nook x27 (ripe), wild plant x22.
                    string seed = "BasicSingleHarvestPlantSeed";
                    foreach (int x in new[] { 14, 16, 18, 20, 27 })
                    {
                        GameObject pb = Ensure("PB" + x, "PlanterBox", R(x == 27 ? 6 : x, 11), o);
                        var plot = pb.GetComponent<PlantablePlot>();
                        if (plot.Occupant == null) plot.ForceDeposit(Spawn(seed, Grid.PosToCell(pb)));
                    }
                    if (Obj("WILD") == null)
                    {
                        GameObject wild = Spawn("BasicSingleHarvestPlant", R(24, 11), Grid.SceneLayer.BuildingBack);
                        Put("WILD", wild);
                    }
                    yield return RunFor(1f);
                    foreach (int x in new[] { 14, 16, 18, 27 })
                    {
                        GameObject plant = Obj("PB" + x).GetComponent<PlantablePlot>().Occupant;
                        Put("P" + x, plant);
                        plant.GetComponent<Growing>().OverrideMaturityLevel(1f);
                    }
                    Put("P20", Obj("PB20").GetComponent<PlantablePlot>().Occupant);
                    yield return RunFor(2f);
                    foreach (string k in new[] { "P14", "P16", "P18", "P27", "WILD" })
                    {
                        GameObject pl = Obj(k);
                        pl.GetComponent<Growing>().OverrideMaturityLevel(1f);
                        if (!pl.GetComponent<Harvestable>().CanBeHarvested) pl.GetComponent<Harvestable>().SetCanBeHarvested(true);
                        var hd = pl.GetComponent<HarvestDesignatable>();
                        hd.SetHarvestWhenReady(true);
                        hd.MarkForHarvest();
                    }
                    yield return Kit.Frames(3);
                    var dock = DockC("D1");
                    foreach (string k in new[] { "P14", "P16", "P18", "P27", "P20", "WILD" })
                    {
                        GameObject pl = Obj(k);
                        var h = pl.GetComponent<Harvestable>();
                        var wt = RemoteWork.extraTargets.TryGetValue(h, out RemoteWork.WorkTarget t) ? t : null;
                        o.Append("  ").Append(k).Append(' ').Append(pl.GetProperName()).Append(" @").Append(XY(pl)).Append(" canHarvest=").Append(h.CanBeHarvested).Append(" chore=").Append(h.chore != null).Append(" target=").Append(wt != null)
                            .Append(" listed=").Append(wt != null && dock.providers.Contains(wt)).Append(" reachable=").Append(wt != null && RemoteWork.Reachable(dock, wt)).Append('\n');
                    }
                    foreach (string s in StatusTips(Obj("D1"))) o.Append("    ").Append(s).Append('\n');
                    r.Check(StatusTips(Obj("D1")).Any(x => x.Contains("plant(s)")), "dock status counts plants");
                    var stP27 = RemoteWork.extraTargets[Obj("P27").GetComponent<Harvestable>()];
                    r.Check(!RemoteWork.Reachable(dock, stP27), "sealed-nook plant not reachable (not counted)");
                    // Run until the robot is harvesting, then stop for a picture.
                    bool[] ok = new bool[1];
                    float xp0 = Dupe("O").GetComponent<MinionResume>().TotalExperienceGained;
                    File.WriteAllText(Path.Combine(Dir, "b9xp.txt"), K(xp0) + "," + K(Now));
                    yield return RunUntil(() => dock.RemoteWorker.ActivelyWorking && dock.RemoteWorker.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType == Db.Get().ChoreTypes.Harvest
                        && dock.RemoteWorker.GetComponent<WorkerBase>().GetState() == WorkerBase.State.Working, 150f, ok);
                    yield return RunFor(0.6f);
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(dock.RemoteWorker.transform.position + new Vector3(0, 0.5f, 0), 5f);
                    yield return Kit.Frames(6);
                    o.Append("  robot harvesting=").Append(ok[0]).Append(" ").Append(DockLine("D1")).Append(" anim=").Append(dock.RemoteWorker.GetComponent<KBatchedAnimController>().currentAnim).Append('\n');
                    r.Check(ok[0], "robot started a Harvest chore");
                    break;
                }
                case "farm2":
                {
                    var dock = DockC("D1");
                    bool[] ok = new bool[1];
                    var order = new List<string>();
                    float t0 = Now;
                    Func<string, bool> done = k => !Obj(k).GetComponent<Harvestable>().CanBeHarvested;
                    yield return RunUntil(() => done("P14") && done("P16") && done("P18") && Term.worker == null && dock.RemoteWorker.Docked, 250f, ok, () =>
                    {
                        foreach (string k in new[] { "P14", "P16", "P18" }) if (done(k) && !order.Any(x => x.StartsWith(k))) order.Add(k + "@" + K(Now - t0) + " by " + (Obj(k).GetComponent<Harvestable>().completed_by?.name ?? "?"));
                    });
                    string[] xp = File.ReadAllText(Path.Combine(Dir, "b9xp.txt")).Split(',');
                    float xp1 = Dupe("O").GetComponent<MinionResume>().TotalExperienceGained;
                    o.Append("  harvest order: ").Append(string.Join(", ", order.ToArray())).Append("; all=").Append(ok[0]).Append(" after ").Append(K(Now - t0)).Append(" s\n");
                    o.Append("  crop on the floor: ").Append(string.Join(", ", Loose(RW, 9, 11, 26, 14).Select(x => x.PrefabID().Name + " " + K(x.PrimaryElement.Units) + "@" + XY(x.gameObject)))).Append('\n');
                    o.Append("  nook plant P27: canHarvest=").Append(Obj("P27").GetComponent<Harvestable>().CanBeHarvested).Append("; operator XP ").Append(xp[0]).Append(" -> ").Append(K(xp1)).Append(" (share ").Append(GetOpt("RemoteWorkExperience")).Append("%)\n");
                    var levels = Dupe("O").GetComponent<AttributeLevels>();
                    o.Append("  operator attribute levels: ").Append(string.Join(", ", new[] { "Botanist", "Machinery", "Athletics" }.Select(a => a + " " + K(levels.GetAttributeLevel(a).experience)))).Append('\n');
                    r.Check(ok[0] && order.All(x => x.Contains("RemoteWorker")), "three ripe plants harvested by the Remote Worker", string.Join(", ", order.ToArray()));
                    r.Check(Obj("P27").GetComponent<Harvestable>().CanBeHarvested, "unreachable plant left alone");
                    r.Check(xp1 > F(xp[0]), "operator gained experience from remote harvesting");
                    break;
                }
                case "uproot":
                {
                    var dock = DockC("D1");
                    GameObject p20 = Obj("P20"), wild = Obj("WILD");
                    p20.GetComponent<Uprootable>().MarkForUproot(false);
                    wild.GetComponent<Uprootable>().MarkForUproot(false);
                    var wtW = RemoteWork.extraTargets.TryGetValue(wild.GetComponent<Uprootable>(), out var tw) ? tw : null;
                    o.Append("  wild uproot target offers chore=").Append(wtW?.RemoteDockChore != null).Append("; planter offers=").Append(RemoteWork.extraTargets[p20.GetComponent<Uprootable>()].RemoteDockChore != null).Append('\n');
                    bool[] ok = new bool[1];
                    float t0 = Now;
                    var seen = new HashSet<string>();
                    yield return RunUntil(() => (p20 == null || Obj("P20") == null || Obj("PB20").GetComponent<PlantablePlot>().Occupant == null) && Term.worker == null && dock.RemoteWorker.Docked, 120f, ok, () =>
                    {
                        string ch = dock.RemoteWorker.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id; if (ch != null) seen.Add(ch);
                    });
                    o.Append("  planter plant uprooted=").Append(ok[0]).Append(" after ").Append(K(Now - t0)).Append(" s; robot chores ").Append(string.Join(",", seen.ToArray())).Append("; wild plant still there=").Append(Obj("WILD") != null).Append('\n');
                    r.Check(ok[0] && seen.Contains("Uproot"), "planter plant uprooted by the Remote Worker");
                    r.Check(Obj("WILD") != null && wtW?.RemoteDockChore == null, "wild plant not offered to the robot, still there");
                    wild.GetComponent<Uprootable>().ForceCancelUproot();
                    break;
                }
                case "switch":
                {
                    var dock = DockC("D1");
                    GameObject c3 = Obj("C3");
                    var be = c3.GetComponent<BuildingEnabledButton>();
                    var sw = Obj("SW").GetComponent<Switch>();
                    bool sw0 = sw.IsSwitchedOn, en0 = be.IsEnabled;
                    be.OnMenuToggle();
                    sw.openSwitch.Toggle(sw.openToggleIndex);
                    o.Append("  queued: C3 enabled=").Append(en0).Append(" toggle queued=").Append(c3.GetComponent<Toggleable>().IsToggleQueued(be.ToggleIdx)).Append("; switch on=").Append(sw0).Append('\n');
                    bool[] ok = new bool[1];
                    var seen = new HashSet<string>();
                    float t0 = Now;
                    yield return RunUntil(() => be.IsEnabled != en0 && sw.IsSwitchedOn != sw0 && Term.worker == null && dock.RemoteWorker.Docked, 150f, ok, () =>
                    {
                        string ch = dock.RemoteWorker.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id; if (ch != null) seen.Add(ch);
                    });
                    o.Append("  after ").Append(K(Now - t0)).Append(" s: C3 enabled=").Append(be.IsEnabled).Append(" switch on=").Append(sw.IsSwitchedOn).Append(" robot chores ").Append(string.Join(",", seen.ToArray())).Append('\n');
                    r.Check(ok[0] && seen.Contains("Toggle"), "building disable and switch flip done by the Remote Worker");
                    be.OnMenuToggle();
                    yield return RunUntil(() => be.IsEnabled == en0 && Term.worker == null && dock.RemoteWorker.Docked, 120f, ok);
                    r.Check(ok[0], "building enabled again by the robot");
                    break;
                }
                case "build2":
                {
                    // Batch 13: the compact lab (L2 row only): controller, D1, C3, switch.
                    GravitasToolkit.Core.Feature f = Kit.Feature("RemoteWork");
                    r.Check(f != null && f.Active && !f.Broken, "RemoteWork active");
                    Ensure("GT", "DevGenerator", R(1, 11), o);
                    Ensure("T", "RemoteWorkTerminal", R(4, 11), o);
                    Ensure("GD1", "DevGenerator", R(9, 13), o);
                    Ensure("D1", "RemoteWorkerDock", R(10, 11), o);
                    Ensure("C3", "RockCrusher", R(28, 11), o); Ensure("G3", "DevGenerator", R(33, 11), o);
                    Ensure("SW", "Switch", R(20, 12), o);
                    yield return Kit.Frames(5);
                    yield return Wire(Obj("GT"), Obj("T"));
                    yield return Wire(Obj("GD1"), Obj("D1"));
                    yield return Wire(Obj("G3"), Obj("C3"));
                    Obj("D1").GetComponent<Storage>().Store(SpawnKg(SimHashes.Steel, Grid.PosToCell(Obj("D1")), 200f), true);
                    PutStore(Obj("D1").GetComponent<Storage>(), SimHashes.CrudeOil, 40f);
                    SetDatabanks(Obj("T"), 10f);
                    Queue(Obj("C3").GetComponent<ComplexFabricator>(), 0);
                    Term.FutureDock = DockC("D1");
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => DockC("D1").RemoteWorker != null, 20f, ok);
                    yield return RunFor(4f);
                    o.Append("  ").Append(DockLine("D1")).Append("\n  ").Append(TermLine("T")).Append('\n');
                    r.Check(ok[0], "D1 made its Remote Worker");
                    r.Check(Obj("D1").GetComponent<Operational>().IsOperational && Obj("T").GetComponent<Operational>().IsOperational, "dock and controller operational");
                    break;
                }
                case "nextharvest":
                {
                    // Batch 13: after forcing the cached "robot has a working loop" check (the running build had the name bug), wait for
                    // the robot's next harvest start and report the animation it plays.
                    var dock = DockC("D1");
                    if (!r.Require(dock != null && dock.RemoteWorker != null, "D1 and its robot")) yield break;
                    StandardWorker rob = dock.RemoteWorker.GetComponent<StandardWorker>();
                    KBatchedAnimController ctl = rob.GetComponent<KBatchedAnimController>();
                    o.Append("  HasAnim(\"working_loop\")=").Append(RemoteWork.HasAnim(ctl.AnimFiles, "working_loop")).Append(" HasAnim(HashedString.ToString())=").Append(RemoteWork.HasAnim(ctl.AnimFiles, new HashedString("working_loop").ToString())).Append('\n');
                    RemoteWork.workLoopState = RemoteWork.HasAnim(ctl.AnimFiles, "working_loop") ? 1 : 0;
                    Workable cur = rob.GetWorkable();
                    bool[] ok = new bool[1];
                    // Make sure there is something left to harvest.
                    foreach (string k in new[] { "P14", "P16", "P18" })
                    {
                        GameObject pl = Obj(k);
                        if (pl == null) continue;
                        pl.GetComponent<Growing>().OverrideMaturityLevel(1f);
                        if (!pl.GetComponent<Harvestable>().CanBeHarvested) pl.GetComponent<Harvestable>().SetCanBeHarvested(true);
                        pl.GetComponent<HarvestDesignatable>().MarkForHarvest();
                    }
                    yield return RunUntil(() => rob.GetState() == WorkerBase.State.Working && rob.GetWorkable() is Harvestable && rob.GetWorkable() != cur, 150f, ok);
                    yield return RunFor(1.2f);
                    KAnim.Anim a = ctl.GetCurrentAnim();
                    o.Append("  new harvest=").Append(ok[0]).Append(" anim=").Append(a?.name).Append(" file=").Append(a?.animFile?.name).Append(" synchronize=").Append(rob.GetWorkable()?.synchronizeAnims).Append('\n');
                    r.Check(ok[0] && a != null && a.name.StartsWith("working") && a.animFile != null && a.animFile.name == "anim_interacts_planttender_kanim", "robot plays the plant-tending working animation while harvesting");
                    Kit.Deselect();
                    foreach (MinionIdentity mi in Kit.Dupes()) if (Math.Abs(mi.transform.position.x - rob.transform.position.x) < 3f && Math.Abs(mi.transform.position.y - rob.transform.position.y) < 2f) { mi.GetComponent<ChoreDriver>().StopChore(); mi.transform.SetPosition(Grid.CellToPos(R(15, 11), CellAlignment.Bottom, Grid.SceneLayer.Move)); }
                    CameraController.Instance.SnapTo(rob.transform.position + new Vector3(0, 0.5f, 0), 5f);
                    yield return Kit.Frames(6);
                    break;
                }
                case "suitdock":
                {
                    // Batch 13: a suit dock destroyed while its automatic request (and status) is shown logs no warning.
                    string logPath = Kit.PlayerLog;
                    Func<long> len = () => { using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) return fs.Length; };
                    long l0 = len();
                    GameObject sd = Build("SuitLocker", R(13, 11), o);
                    yield return RunFor(1f);
                    var asd = sd.GetComponent<GravitasToolkit.Features.AutoSuitDock>();
                    if (!r.Require(asd != null, "AutoSuitDock on the dock")) yield break;
                    asd.StartAutoRequest();
                    yield return Kit.Frames(3);
                    o.Append("  request open: ").Append(asd.fetchChore != null).Append(" status shown: ").Append(asd.showingStatus).Append(" [").Append(Status(sd)).Append("]\n");
                    Chore fc = asd.fetchChore;
                    Util.KDestroyGameObject(sd);
                    yield return RunFor(1f);
                    string added;
                    using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { fs.Seek(l0, SeekOrigin.Begin); added = new StreamReader(fs).ReadToEnd(); }
                    o.Append("  new log lines with GravitasToolkit: ").Append(string.Join(" / ", added.Split('\n').Where(x => x.Contains("[GravitasToolkit]") || x.Contains("Exception")).ToArray())).Append('\n');
                    r.Check(!added.Contains("AutoSuitDelivery"), "no AutoSuitDelivery warning when the dock is destroyed with a request open");
                    o.Append("  request chore after destroy: isNull=").Append(fc == null || fc.isNull).Append(" isComplete=").Append(fc != null && fc.isComplete).Append('\n');
                    break;
                }
                case "toggles":
                {
                    // Batch 13 (a): no toggle line with a switch nearby but nothing queued; one after queuing one (paused, so it stays queued).
                    if (!r.Require(RW.x != 0 && DockC("D1") != null && Obj("SW") != null, "rw lab with D1 and SW")) yield break;
                    Kit.Pause();
                    yield return Kit.Frames(3);
                    string before = string.Join(" | ", StatusTips(Obj("D1")).ToArray());
                    o.Append("  before: ").Append(before).Append('\n');
                    r.Check(!before.Contains("toggle errand"), "switch nearby, nothing queued: no toggle errand count");
                    Switch sw = Obj("SW").GetComponent<Switch>();
                    sw.openSwitch.Toggle(sw.openToggleIndex);
                    yield return Kit.Frames(5);
                    string after = string.Join(" | ", StatusTips(Obj("D1")).ToArray());
                    o.Append("  queued: ").Append(sw.openSwitch.IsToggleQueued(sw.openToggleIndex)).Append(" after: ").Append(after).Append('\n');
                    r.Check(after.Contains("1 toggle errand"), "one queued toggle: dock says 1 toggle errand(s)");
                    // Let the robot do it so later steps start clean.
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => !sw.openSwitch.IsToggleQueued(sw.openToggleIndex) && Term.worker == null && DockC("D1").RemoteWorker.Docked, 120f, ok);
                    o.Append("  toggle done by then: ").Append(ok[0]).Append('\n');
                    break;
                }
                case "dupeharvest":
                {
                    // Batch 13 (b): a Duplicant harvesting still plays its own animation (controller unlinked so the robot keeps out).
                    if (!r.Require(RW.x != 0 && Obj("PB16") != null && Dupe("H") != null, "rw lab with planter PB16 and hauler H")) yield break;
                    var link = Obj("T").GetComponent<RemoteWork.TerminalLink>();
                    link.SetHomeByPlayer(null); Term.FutureDock = null;
                    var plot = Obj("PB16").GetComponent<PlantablePlot>();
                    if (plot.Occupant == null) plot.ForceDeposit(Spawn("BasicSingleHarvestPlantSeed", Grid.PosToCell(Obj("PB16"))));
                    yield return RunFor(1f);
                    GameObject pl = plot.Occupant;
                    if (!r.Require(pl != null, "plant in PB16")) yield break;
                    pl.GetComponent<Growing>().OverrideMaturityLevel(1f);
                    yield return RunFor(1f);
                    if (!pl.GetComponent<Harvestable>().CanBeHarvested) pl.GetComponent<Harvestable>().SetCanBeHarvested(true);
                    pl.GetComponent<HarvestDesignatable>().SetHarvestWhenReady(true);
                    pl.GetComponent<HarvestDesignatable>().MarkForHarvest();
                    MinionIdentity h = Dupe("H");
                    yield return PutDupe(h, R(19, 11), null);
                    Permit(h, false, false, true, false);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => h.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType == Db.Get().ChoreTypes.Harvest && h.GetComponent<WorkerBase>().GetState() == WorkerBase.State.Working, 90f, ok, () => FillDupe(h));
                    yield return RunFor(0.6f);
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(h.transform.position + new Vector3(0, 0.5f, 0), 5f);
                    yield return Kit.Frames(6);
                    o.Append("  Duplicant harvesting=").Append(ok[0]).Append(" anim=").Append(h.GetComponent<KBatchedAnimController>().currentAnim).Append(" plant anim=").Append(pl.GetComponent<KBatchedAnimController>().currentAnim).Append('\n');
                    r.Check(ok[0], "Duplicant harvests a planter crop (screenshot now)");
                    break;
                }
                case "relink":
                {
                    Permit(Dupe("H"), false, true, false, false);
                    Obj("T").GetComponent<RemoteWork.TerminalLink>().SetHomeByPlayer(DockC("D1"));
                    Term.FutureDock = DockC("D1");
                    yield return Kit.Frames(2);
                    o.Append("  ").Append(TermLine("T")).Append('\n');
                    break;
                }
                case "mg":
                {
                    // Batch 13 (e): a Remote Worker on a Manual Generator: 400 W, no Athletics line.
                    if (!r.Require(RW.x != 0 && DockC("D1") != null && Term != null, "rw lab with D1 and controller")) yield break;
                    GameObject mg = Ensure("MGR", "ManualGenerator", R(22, 11), o), bt = Ensure("BTR", "Battery", R(25, 11), o);
                    yield return Kit.Frames(3);
                    yield return Wire(mg, bt);
                    Term.FutureDock = DockC("D1");
                    yield return RunFor(2f);
                    var man = mg.GetComponent<ManualGenerator>();
                    var gen = mg.GetComponent<Generator>();
                    Battery bat = bt.GetComponent<Battery>();
                    o.Append("  MG listed by D1=").Append(DockC("D1").providers.Contains(mg.GetComponent<IRemoteDockWorkTarget>())).Append('\n');
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => man.worker is RemoteWorker && mg.GetComponent<Operational>().IsActive, 150f, ok, () => { bat.joulesAvailable = 0f; Refill(null); });
                    if (!r.Check(ok[0], "the Remote Worker runs the Manual Generator", "worker=" + (man.worker == null ? "-" : man.worker.name) + " " + DockLine("D1"))) yield break;
                    float wMin = 9999f, wMax = 0f;
                    var lines = new HashSet<string>();
                    yield return RunFor(4f, 2);
                    for (int i = 0; i < 20; i++)
                    {
                        bat.joulesAvailable = 0f;
                        if (man.worker is RemoteWorker) { wMin = Mathf.Min(wMin, gen.WattageRating); wMax = Mathf.Max(wMax, gen.WattageRating); foreach (string s in StatusTips(mg, true)) lines.Add(s); }
                        yield return RunFor(0.3f);
                    }
                    o.Append("  wattage while the robot runs it ").Append(K(wMin)).Append("..").Append(K(wMax)).Append(" W; status lines: ").Append(string.Join(" | ", lines.ToArray())).Append('\n');
                    r.Check(wMin == 400f && wMax == 400f, "400 W with the Remote Worker", K(wMin) + ".." + K(wMax));
                    r.Check(!lines.Any(x => x.Contains("Athletics")), "no Athletics bonus line");
                    bat.AddEnergy(bat.Capacity);
                    break;
                }
                case "follow":
                {
                    // Regression: follow-the-work between two local docks.
                    var term = Term;
                    RemoteWorkerDock d1 = DockC("D1"), d2 = DockC("D2");
                    term.FutureDock = d1;
                    var f5 = Obj("C5").GetComponent<ComplexFabricator>();
                    Queue(f5, 1);
                    bool[] ok = new bool[1];
                    float t0 = Now;
                    yield return RunUntil(() => term.CurrentDock == d2, 15f, ok);
                    r.Check(ok[0], "controller follows the work to D2", "after " + K(Now - t0) + " s");
                    yield return RunUntil(() => f5.GetRecipeQueueCount(CrushRecipe(f5)) == 0 && term.worker == null && d2.terminal == null, 200f, ok);
                    yield return RunUntil(() => term.CurrentDock == d1, 15f, ok);
                    r.Check(ok[0], "controller returns to its home dock D1");
                    o.Append("  ").Append(TermLine("T")).Append('\n');
                    break;
                }
                case "power":
                {
                    float tOff = -1f; string seen = "";
                    var s = new JobStats();
                    yield return Job("C3", "D1", RW, 1, 250f, s, o, null, js =>
                    {
                        if (tOff < 0 && js.worked && Term.worker != null) { tOff = Now; GravitasToolkit.Core.Options.Instance.RemoteWorkRealPower = false; GravitasToolkit.Core.FeatureRegistry.ApplyOptions(); }
                        else if (tOff > 0 && Now - tOff > 2f && Now - tOff < 3f) seen = "off+2s: dock " + K(Obj("D1").GetComponent<EnergyConsumer>().WattsUsed) + " W controller " + K(Obj("T").GetComponent<EnergyConsumer>().WattsUsed) + " W, job running " + (Term.worker != null);
                    });
                    GravitasToolkit.Core.Options.Instance.RemoteWorkRealPower = true; GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
                    o.Append("  ").Append(seen).Append('\n');
                    r.Check(seen.Contains("dock 0 W controller 0 W, job running True"), "real power off mid-job: 0 W, job continues");
                    break;
                }
                case "opts":
                {
                    var dock = DockC("D1");
                    Func<string> st = () => string.Join(" | ", StatusTips(Obj("D1")).Select(x => x.Split(new[] { " || " }, StringSplitOptions.None)[0]));
                    o.Append("  all on: ").Append(st()).Append('\n');
                    SetOpt("RemoteWorkFarming=false", o); yield return Kit.Frames(2);
                    var ripe = Obj("P27") != null ? RemoteWork.extraTargets[Obj("P27").GetComponent<Harvestable>()] : null;
                    o.Append("  farming off: ").Append(st()).Append(" nook plant offers chore=").Append(ripe?.RemoteDockChore != null).Append('\n');
                    r.Check(!st().Contains("plant"), "farming off: no plants counted");
                    SetOpt("RemoteWorkFarming=true", o);
                    SetOpt("RemoteWorkSwitches=false", o); yield return Kit.Frames(2);
                    o.Append("  switches off: ").Append(st()).Append('\n');
                    r.Check(!st().Contains("switch"), "switches off: no switches counted");
                    SetOpt("RemoteWorkSwitches=true", o);
                    SetOpt("RemoteWorkLightUpkeep=false", o);
                    yield return RunFor(2f);
                    o.Append("  upkeep off: ").Append(Flags(Obj("D1"))).Append(" delivery paused=").Append(Obj("D1").GetComponent<ManualDeliveryKG>().IsPaused).Append(" status=[").Append(Status(Obj("D1"))).Append("]\n");
                    r.Check(!Obj("D1").GetComponent<Operational>().IsOperational, "upkeep off: pipeless dock not operational (game's pipe rule)");
                    SetOpt("RemoteWorkLightUpkeep=true", o);
                    yield return RunFor(2f);
                    r.Check(Obj("D1").GetComponent<Operational>().IsOperational, "upkeep on again: operational", Flags(Obj("D1")));
                    // Real power off mid-job.
                    var fab = Obj("C3").GetComponent<ComplexFabricator>();
                    Queue(fab, 1);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => dock.RemoteWorker.ActivelyWorking && Term.worker != null, 120f, ok);
                    float w1 = Obj("D1").GetComponent<EnergyConsumer>().WattsUsed, wt1 = Obj("T").GetComponent<EnergyConsumer>().WattsUsed;
                    SetOpt("RemoteWorkRealPower=false", o);
                    yield return RunFor(2f);
                    float w2 = Obj("D1").GetComponent<EnergyConsumer>().WattsUsed, wt2 = Obj("T").GetComponent<EnergyConsumer>().WattsUsed;
                    bool still = Term.worker != null;
                    SetOpt("RemoteWorkRealPower=true", o);
                    yield return RunFor(2f);
                    float w3 = Obj("D1").GetComponent<EnergyConsumer>().WattsUsed;
                    o.Append("  mid-job W dock/controller: on ").Append(K(w1)).Append('/').Append(K(wt1)).Append(", power option off ").Append(K(w2)).Append('/').Append(K(wt2)).Append(" (job still running ").Append(still).Append("), on again ").Append(K(w3)).Append('\n');
                    r.Check(w2 == 0f && wt2 == 0f, "real power off: 0 W while working");
                    yield return RunUntil(() => fab.GetRecipeQueueCount(CrushRecipe(fab)) == 0 && Term.worker == null && dock.RemoteWorker.Docked, 200f, ok);
                    // Master switch.
                    SetOpt("RemoteWork=false", o);
                    yield return RunFor(2f);
                    bool c3 = dock.providers.Contains(Obj("C3").GetComponent<IRemoteDockWorkTarget>());
                    o.Append("  master off: ").Append(DockLine("D1")).Append(" status=[").Append(Status(Obj("D1"))).Append("] T=[").Append(Status(Obj("T"))).Append("]\n");
                    r.Check(!c3 && !st().Contains("reach") && Obj("D1").GetComponent<RangeVisualizer>().RangeMax.x == 12 && !Obj("D1").GetComponent<Operational>().IsOperational, "master off: 12-tile row reach, no status lines, game's pipe rule");
                    SetOpt("RemoteWork=true", o);
                    yield return RunFor(2f);
                    r.Check(dock.providers.Contains(Obj("C3").GetComponent<IRemoteDockWorkTarget>()) && Obj("D1").GetComponent<Operational>().IsOperational, "master on: back");
                    o.Append("  ").Append(DockLine("D1")).Append('\n');
                    break;
                }
            }
        }

        // ================================================================== off-world

        private static IEnumerator Ow(string[] p, StringBuilder o, Report r)
        {
            var term = Term;
            var link = Obj("T")?.GetComponent<RemoteWork.TerminalLink>();
            switch (p[1])
            {
                case "reset":
                {
                    foreach (string k in new[] { "D4", "C4", "G4", "GD4" }) Kill(Obj(k));
                    var d = Objs(); foreach (string k in new[] { "D4", "C4", "G4", "GD4" }) d.Remove(k);
                    File.WriteAllLines(ObjFile, d.Select(kv => kv.Key + "=" + kv.Value).ToArray());
                    OW.x = 0; OW.y = 0; SaveLabs();
                    yield return Kit.Frames(3);
                    o.Append("  off-world lab reset\n");
                    break;
                }
                case "build":
                {
                    // A controller alone on this asteroid first: auto-link must not reach for a dock elsewhere.
                    GameObject t2 = Build("RemoteWorkTerminal", L(OW, 26, 1), o);
                    GameObject g2 = Build("DevGenerator", L(OW, 30, 1), o);
                    yield return Wire(g2, t2);
                    yield return RunFor(4f);
                    o.Append("  lone controller on ").Append(ClusterManager.Instance.GetWorld(OW.world).GetProperName()).Append(": dock=").Append(t2.GetComponent<RemoteWorkTerminal>().CurrentDock?.GetProperName() ?? "none").Append('\n');
                    r.Check(t2.GetComponent<RemoteWorkTerminal>().CurrentDock == null, "auto-link never picks an off-world dock");
                    Kill(t2);
                    GameObject gd = Ensure("GD4", "DevGenerator", L(OW, 1, 1), o);
                    GameObject d4 = Ensure("D4", "RemoteWorkerDock", L(OW, 3, 1), o);
                    GameObject c4 = Ensure("C4", "RockCrusher", L(OW, 14, 1), o);
                    GameObject g4 = Ensure("G4", "DevGenerator", L(OW, 18, 1), o);
                    yield return Kit.Frames(4);
                    yield return Wire(gd, d4);
                    yield return Wire(g4, c4);
                    // Pipe stubs (for the without-the-mod check: a fed oil pipe and an emptied gunk pipe).
                    Building b = d4.GetComponent<Building>();
                    yield return DragAt("LiquidConduit", new List<int> { b.GetUtilityInputCell(), Grid.CellRight(b.GetUtilityInputCell()) });
                    yield return DragAt("LiquidConduit", new List<int> { b.GetUtilityOutputCell(), Grid.CellRight(b.GetUtilityOutputCell()) });
                    d4.GetComponent<Storage>().Store(SpawnKg(SimHashes.Steel, Grid.PosToCell(d4), 200f), true);
                    PutStore(d4.GetComponent<Storage>(), SimHashes.CrudeOil, 40f);
                    Queue(c4.GetComponent<ComplexFabricator>(), 0);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => DockC("D4").RemoteWorker != null, 20f, ok);
                    yield return RunFor(3f);
                    o.Append("  ").Append(DockLine("D4")).Append('\n');
                    r.Check(ok[0] && d4.GetComponent<Operational>().IsOperational, "off-world dock built with its robot");
                    break;
                }
                case "side":
                {
                    // Controller selected: its side screen lists the off-world dock.
                    GameObject t = Obj("T");
                    if (ClusterManager.Instance.activeWorldId != RW.world) ClusterManager.Instance.SetActiveWorld(RW.world);
                    yield return Kit.Frames(3);
                    Kit.Select(t);
                    Kit.Focus(t, 10f);
                    yield return Kit.Frames(12);
                    var ss = Kit.SideScreen<RemoteWorkTerminalSidescreen>();
                    if (!r.Require(ss != null, "Remote Controller side screen open")) break;
                    var rows = new List<string>();
                    for (int i = 0; i < ss.rowContainer.childCount; i++)
                    {
                        Transform row = ss.rowContainer.GetChild(i);
                        if (!row.gameObject.activeSelf) continue;
                        rows.Add(string.Join(" / ", Kit.Texts(row.gameObject)));
                    }
                    o.Append("  rows: ").Append(string.Join(" || ", rows.ToArray())).Append('\n');
                    RectTransform rt = ss.transform as RectTransform;
                    Vector3[] v = new Vector3[4]; rt.GetWorldCorners(v);
                    o.Append("  side screen rect x=").Append(K(v.Min(q => q.x))).Append(" y=").Append(K(Screen.height - v.Max(q => q.y))).Append(" w=").Append(K(v.Max(q => q.x) - v.Min(q => q.x))).Append(" h=").Append(K(v.Max(q => q.y) - v.Min(q => q.y))).Append('\n');
                    r.Check(rows.Any(x => x.Contains(DockC("D4").GetProperName().Replace("<b>", "")) || x.Contains("hex")), "off-world dock listed with its distance and cost");
                    break;
                }
                case "link":
                {
                    SetDatabanks(Obj("T"), 10f);
                    term.FutureDock = DockC("D4");
                    yield return RunFor(2f);
                    o.Append("  ").Append(TermLine("T")).Append('\n');
                    foreach (string s in StatusTips(Obj("T"))) o.Append("    ").Append(s).Append('\n');
                    float expect = Convert.ToSingle(GetOpt("RemoteWorkDatabankBase")) + Convert.ToSingle(GetOpt("RemoteWorkDatabankPerHex")) * link.Hexes;
                    o.Append("  expected cost ").Append(K(expect)).Append(" per cycle at ").Append(link.Hexes).Append(" hexes; DatabanksPerCycle=").Append(K(RemoteWork.DatabanksPerCycle(link.Hexes))).Append('\n');
                    r.Check(link.offWorld && link.Hexes > 0 && term.CurrentDock == DockC("D4"), "controller linked to the off-world dock");
                    break;
                }
                case "job":
                {
                    var s = new JobStats();
                    yield return Job("C4", "D4", OW, 1, 250f, s, o);
                    float per = RemoteWork.DatabanksPerCycle(link.Hexes);
                    float expected = per * s.billSec / 600f;
                    o.Append("  databanks used ").Append(K(s.banks0 - s.banks1)).Append(" vs expected ").Append(K(expected)).Append(" (").Append(K(per)).Append("/cycle x ").Append(K(s.billSec)).Append(" s); one off-world job ").Append(K(s.time)).Append(" game s\n");
                    r.Check(s.done && s.worked, "off-world job completed");
                    r.Check(Mathf.Abs((s.banks0 - s.banks1) - expected) <= Mathf.Max(0.02f, expected * 0.1f), "databanks consumed match base + per hex x distance");
                    break;
                }
                case "starve":
                {
                    var dock = DockC("D4");
                    var fab = Obj("C4").GetComponent<ComplexFabricator>();
                    SetDatabanks(Obj("T"), 5f);
                    Queue(fab, 2);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => link.JobRunning(dock), 120f, ok);
                    o.Append("  running: ").Append(TermLine("T")).Append('\n');
                    SetDatabanks(Obj("T"), 0.01f);
                    float t0 = Now, tEnd = -1;
                    yield return RunUntil(() => term.worker == null && dock.terminal == null, 20f, ok, () => { if (tEnd < 0 && !link.JobRunning(dock)) tEnd = Now - t0; });
                    yield return RunFor(3f);
                    string st = Status(Obj("T"));
                    o.Append("  out of databanks: stopped after ").Append(K(tEnd)).Append(" s ok=").Append(ok[0]).Append("; status [").Append(st).Append("]; ").Append(TermLine("T")).Append('\n');
                    r.Check(ok[0] && st.Contains("No Databanks for off-world control"), "job stops cleanly with the No Databanks status");
                    yield return RunFor(10f);
                    r.Check(term.worker == null && dock.terminal == null, "no restart while empty");
                    o.Append("  robot: ").Append(DockLine("D4")).Append('\n');
                    SetDatabanks(Obj("T"), 6f);
                    yield return RunUntil(() => link.JobRunning(dock), 60f, ok);
                    r.Check(ok[0], "resumes after databanks arrive");
                    yield return RunUntil(() => fab.GetRecipeQueueCount(CrushRecipe(fab)) == 0 && term.worker == null && dock.RemoteWorker.Docked, 250f, ok);
                    o.Append("  queue done=").Append(ok[0]).Append(' ').Append(TermLine("T")).Append('\n');
                    break;
                }
                case "cap":
                {
                    var md = Obj("T").GetComponent<ManualDeliveryKG>();
                    o.Append("  default per hex: cap ").Append(K(md.capacity)).Append('\n');
                    float ph = Convert.ToSingle(GetOpt("RemoteWorkDatabankPerHex"));
                    SetOpt("RemoteWorkDatabankPerHex=10", o);
                    yield return RunFor(2f);
                    o.Append("  per hex 10: cost ").Append(K(RemoteWork.DatabanksPerCycle(link.Hexes))).Append(" -> delivery cap ").Append(K(md.capacity)).Append(" refill ").Append(K(md.refillMass)).Append('\n');
                    r.Check(md.capacity > 10f, "delivery capacity rises with the linked distance cost");
                    SetOpt("RemoteWorkDatabankPerHex=" + ph.ToString(Inv), o);
                    yield return RunFor(2f);
                    break;
                }
                case "follow":
                {
                    term.FutureDock = DockC("D1");
                    SetDatabanks(Obj("T"), 10f);
                    Queue(Obj("C4").GetComponent<ComplexFabricator>(), 1);
                    yield return RunFor(10f);
                    o.Append("  home D1 idle, work at off-world C4: ").Append(TermLine("T")).Append('\n');
                    r.Check(term.CurrentDock == DockC("D1"), "follow-the-work never moves to an off-world dock");
                    Queue(Obj("C4").GetComponent<ComplexFabricator>(), 0);
                    break;
                }
                case "offopt":
                {
                    term.FutureDock = DockC("D4");
                    SetOpt("RemoteWorkOffWorld=false", o);
                    Queue(Obj("C4").GetComponent<ComplexFabricator>(), 1);
                    yield return RunFor(10f);
                    string st = Status(Obj("T"));
                    o.Append("  off-world off: [").Append(st).Append("] ").Append(TermLine("T")).Append('\n');
                    r.Check(st.Contains("Off-world control is switched off") && term.worker == null && !link.CanStartJob, "off-world option off: blocked with its status");
                    SetOpt("RemoteWorkOffWorld=true", o);
                    Queue(Obj("C4").GetComponent<ComplexFabricator>(), 0);
                    yield return RunFor(2f);
                    break;
                }
                case "post":
                {
                    o.Append("  ").Append(TermLine("T")).Append("\n  ").Append(DockLine("D4")).Append('\n');
                    r.Check(term.CurrentDock == DockC("D4") && link.Home != null, "off-world link kept after load");
                    var s = new JobStats();
                    yield return Job("C4", "D4", OW, 1, 250f, s, o);
                    r.Check(s.done && s.banks0 - s.banks1 > 0f, "billing resumes after load");
                    break;
                }
                case "rows":
                {
                    // Batch 13: ow:rows[:<custom asteroid name>]: the off-world row reads "... X Data Banks/cycle" and names the asteroid.
                    if (!r.Require(OW.x != 0 && DockC("D4") != null && Obj("T") != null, "off-world dock and controller")) yield break;
                    AsteroidNameHolder holder = ClusterManager.Instance.GetWorld(OW.world).GetComponent<AsteroidNameHolder>();
                    string custom = p.Length > 2 ? p[2] : null;
                    string old = holder?.customName;
                    if (custom != null && holder != null) holder.SetCustomName(custom);
                    string worldName = ClusterManager.Instance.GetWorld(OW.world).GetProperName();
                    if (ClusterManager.Instance.activeWorldId != RW.world) ClusterManager.Instance.SetActiveWorld(RW.world);
                    Kit.Deselect();
                    yield return Kit.Frames(3);
                    Kit.Select(Obj("T"));
                    Kit.Focus(Obj("T"), 10f);
                    yield return Kit.Frames(12);
                    var ss = Kit.SideScreen<RemoteWorkTerminalSidescreen>();
                    if (!r.Require(ss != null, "Remote Controller side screen open")) yield break;
                    var rows = new List<string>();
                    for (int i = 0; i < ss.rowContainer.childCount; i++)
                    {
                        Transform row = ss.rowContainer.GetChild(i);
                        if (row.gameObject.activeSelf) rows.Add(string.Join(" / ", Kit.Texts(row.gameObject).ToArray()));
                    }
                    o.Append("  world name now \"").Append(worldName).Append("\"; rows: ").Append(string.Join(" || ", rows.ToArray())).Append('\n');
                    string offRow = rows.FirstOrDefault(x => x.Contains("hex"));
                    r.Check(offRow != null && offRow.Contains("Data Banks/cycle"), "off-world row reads '... Data Banks/cycle'", offRow);
                    if (custom != null)
                    {
                        r.Check(offRow != null && offRow.Contains(custom), "off-world row shows the custom asteroid name", offRow);
                        holder.SetCustomName(old ?? "");
                    }
                    break;
                }
                case "hand":
                {
                    // Batch 13 (d): a controller the player linked to the off-world dock stays there while local work waits.
                    if (!r.Require(OW.x != 0 && DockC("D4") != null && DockC("D1") != null && Obj("C3") != null, "off-world dock, D1 and C3")) yield break;
                    link.SetHomeByPlayer(DockC("D4"));
                    term.FutureDock = DockC("D4");
                    SetDatabanks(Obj("T"), 10f);
                    Queue(Obj("C3").GetComponent<ComplexFabricator>(), 1);
                    var seen = new HashSet<string>();
                    yield return RunFor(15f);
                    for (int i = 0; i < 10; i++) { seen.Add(term.CurrentDock == null ? "none" : term.CurrentDock.GetProperName()); yield return RunFor(0.5f); }
                    o.Append("  docks seen while C3 work waits: ").Append(string.Join(",", seen.ToArray())).Append("; ").Append(TermLine("T")).Append('\n');
                    r.Check(term.CurrentDock == DockC("D4") && seen.Count == 1, "hand-linked off-world dock kept (no follow to D1)");
                    Queue(Obj("C3").GetComponent<ComplexFabricator>(), 0);
                    link.SetHomeByPlayer(DockC("D1"));
                    term.FutureDock = DockC("D1");
                    yield return Kit.Frames(2);
                    break;
                }
                case "local":
                    term.FutureDock = DockC("D1");
                    yield return Kit.Frames(2);
                    o.Append("  ").Append(TermLine("T")).Append('\n');
                    break;
            }
        }

        // ================================================================== rooms

        private static int RoomX(int i) => 1 + 9 * i;
        private static int RoomCell(int i) => M(RoomX(i), 5);

        private static string RoomAt(int cell)
        {
            Room room = Game.Instance.roomProber.GetCavityForCell(cell)?.room;
            return room == null ? "(no room)" : room.roomType.Id;
        }

        private static string RoomDesc(int i)
        {
            CavityInfo cav = Game.Instance.roomProber.GetCavityForCell(RoomCell(i));
            return RoomNames[i] + " room: " + (cav?.room == null ? "(no room)" : cav.room.roomType.Id) + " cells=" + (cav == null ? 0 : cav.NumCells)
                + " [" + (cav == null ? "" : string.Join(",", cav.buildings.Where(b => b != null).Select(b => b.PrefabID().Name))) + "]";
        }

        private static IEnumerator Settle() { yield return RunFor(1.3f); }

        private static GameObject B(string key, string id, int i, int dx, StringBuilder o) { GameObject g = Ensure(key, id, M(RoomX(i) + dx, 5), o); if (g != null && key.StartsWith("V")) Finish(g, ArtableStatuses.ArtableStatusType.LookingOkay); return g; }

        private static void Finish(GameObject art, ArtableStatuses.ArtableStatusType want)
        {
            Artable a = art.GetComponent<Artable>();
            var stages = Db.GetArtableStages().GetPrefabStages(art.PrefabID()).Where(s => s.id != "Default").ToList();
            var st = stages.FirstOrDefault(s => s.statusItem != null && s.statusItem.StatusType == want) ?? stages.Last();
            a.SetStage(st.id, true);
        }

        private static readonly string[] FxIds = { "GravitasToolkit_RoomMuseum", "GravitasToolkit_RoomGallery", "RoomPark", "RoomNatureReserve", "GravitasToolkit_RoomPrivateWashroom", "RoomBathroom", "RoomLatrine", "Showered", "GravitasToolkit_RoomBathhouse", "GravitasToolkit_RoomServiceBay", "FreshOil" };

        private static string Fx(MinionIdentity m)
        {
            Effects fx = m.GetComponent<Effects>();
            string s = string.Join(" ", FxIds.Where(fx.HasEffect).Select(id => id + "(" + K(fx.Get(id).timeRemaining) + "s)"));
            AttributeInstance qol = Db.Get().Attributes.QualityOfLife.Lookup(m);
            string mods = string.Join(", ", Enumerable.Range(0, qol.Modifiers.Count).Select(i => qol.Modifiers[i]).Where(x => x.Description != null && FxIds.Any(id => fx.HasEffect(id) && x.Description == fx.Get(id).effect.Name)).Select(x => x.Description + " " + K(x.Value)));
            return "effects[" + s + "] morale[" + mods + "]";
        }

        private static IEnumerator EnterRoom(MinionIdentity m, int inside, int target)
        {
            m.GetComponent<ChoreDriver>().StopChore();
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPos(M(40, 1), CellAlignment.Bottom, Grid.SceneLayer.Move));
            m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(M(41, 1));
            SpeedControlScreen.Instance.SetSpeed(1); Kit.Unpause();
            bool[] ok = new bool[1];
            yield return Kit.Until(() => Grid.PosToCell(m) == M(41, 1), 15f, ok);
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPos(inside, CellAlignment.Bottom, Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
            m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(target);
            yield return Kit.Until(() => Grid.PosToCell(m) == target, 20f, ok);
            yield return Kit.Frames(5);
            Kit.Pause();
        }

        /// <summary>Drives a real work session on a workable with fixed 0.2 s ticks (game paused), as the chore would. Returns seconds of work.</summary>
        private static float DoWork(MinionIdentity m, Workable w, float maxSeconds, bool restart = false)
        {
            m.GetComponent<ChoreDriver>().StopChore();
            m.GetComponent<Navigator>().Stop();
            WorkerBase worker = m.GetComponent<WorkerBase>();
            worker.StartWork(new WorkerBase.StartWorkInfo(w));
            float t = 0f;
            while (t < maxSeconds)
            {
                if (worker.GetWorkable() == null)
                {
                    if (!restart) break;
                    worker.StartWork(new WorkerBase.StartWorkInfo(w));
                }
                WorkerBase.WorkResult res = worker.Work(0.2f);
                t += 0.2f;
                if (worker.GetState() == WorkerBase.State.PendingCompletion || worker.GetState() == WorkerBase.State.Completing)
                {
                    // The post animation would end it after a real-time wait; finish now (game paused).
                    ((StandardWorker)worker).CompleteWork();
                    if (!restart) break;
                    continue;
                }
                if (res != WorkerBase.WorkResult.InProgress && !restart) break;
            }
            if (worker.GetWorkable() != null) worker.StopWork();
            return t;
        }

        private static IEnumerator Mr(string[] p, StringBuilder o, Report r)
        {
            MinionIdentity m = Dupe("M");
            switch (p[1])
            {
                case "build":
                {
                    r.Check(MoreRooms.Museum != null && MoreRooms.Pantry != null && MoreRooms.Substation != null && MoreRooms.LockerRoom != null && MoreRooms.MudRoom != null && MoreRooms.Bathhouse != null && MoreRooms.Gym != null && MoreRooms.ServiceBay != null,
                        "all eight new room types registered (Gym and Service Bay need the options on at start-up)");
                    // 0 Museum: four sculptures, two masterpieces.
                    for (int k = 0; k < 4; k++) Finish(B("A" + k, "SmallSculpture", 0, k * 2, o), k < 2 ? ArtableStatuses.ArtableStatusType.LookingGreat : ArtableStatuses.ArtableStatusType.LookingOkay);
                    // 1 Pantry: two fridges; one outside in the corridor.
                    B("F1", "Refrigerator", 1, 0, o); B("F2", "Refrigerator", 1, 1, o); Ensure("FO", "Refrigerator", M(RoomX(1), 1), o);
                    // 2 Substation: two batteries; one outside.
                    B("BA1", "Battery", 2, 0, o); B("BA2", "Battery", 2, 2, o); Ensure("BAO", "Battery", M(RoomX(2), 1), o);
                    // 3 Locker Room: two docks and a checkpoint; one dock outside.
                    B("SL1", "SuitLocker", 3, 0, o); B("SL2", "SuitLocker", 3, 1, o); B("SM", "SuitMarker", 3, 3, o); Ensure("SLO", "SuitLocker", M(RoomX(3), 1), o);
                    // 4 Mud Room: two Wash Basins and an Ore Scrubber; the same outside.
                    B("WB1", "WashBasin", 4, 0, o); B("WB2", "WashBasin", 4, 3, o); B("OS", "OreScrubber", 4, 6, o);
                    Ensure("WBO", "WashBasin", M(RoomX(4), 1), o); Ensure("OSO", "OreScrubber", M(RoomX(4) + 4, 1), o);
                    // 5 Bathhouse: two Showers and a Flower Pot.
                    B("SH1", "Shower", 5, 0, o); B("SH2", "Shower", 5, 3, o); B("V5", "SmallSculpture", 5, 6, o);
                    // 6 Gym: two Manual Generators and a Flower Pot; one generator outside.
                    B("MG1", "ManualGenerator", 6, 0, o); B("MG2", "ManualGenerator", 6, 3, o); B("V6", "SmallSculpture", 6, 6, o); Ensure("MGO", "ManualGenerator", M(RoomX(6), 1), o);
                    // 7 Service Bay: Lubrication Station and a Flower Pot.
                    B("OC", "OilChanger", 7, 1, o); B("V7", "SmallSculpture", 7, 4, o);
                    // 8 Private Washroom: Lavatory, Sink, Flower Pot.
                    B("FT", "FlushToilet", 8, 0, o); B("WS", "WashSink", 8, 3, o); B("V8", "SmallSculpture", 8, 6, o);
                    yield return Settle();
                    for (int i = 0; i < 9; i++) o.Append("  ").Append(RoomDesc(i)).Append('\n');
                    string[] want = { "GravitasToolkit_Museum", "GravitasToolkit_Pantry", "GravitasToolkit_Substation", "GravitasToolkit_LockerRoom", "GravitasToolkit_MudRoom", "GravitasToolkit_Bathhouse", "GravitasToolkit_Gym", "GravitasToolkit_ServiceBay", "GravitasToolkit_PrivateWashroom" };
                    for (int i = 0; i < 9; i++) r.Equal(want[i], RoomAt(RoomCell(i)), RoomNames[i] + " room type");
                    o.Append("  corridor: ").Append(RoomAt(M(2, 1))).Append('\n');
                    break;
                }
                case "desc": for (int i = 0; i < 9; i++) o.Append("  ").Append(RoomDesc(i)).Append('\n'); o.Append("  cell world ").Append(Grid.WorldIdx[RoomCell(0)]).Append(" A0 cell ").Append(Grid.PosToCell(Obj("A0"))).Append(" room cell ").Append(RoomCell(0)).Append(" cavity ").Append(Game.Instance.roomProber.GetCavityForCell(Grid.PosToCell(Obj("A0")))?.NumCells).Append('\n'); break;
                case "locker2":
                {
                    MinionIdentity np = Kit.Dupes().Where(IsStandard).FirstOrDefault(x => !x.GetComponent<MinionResume>().HasPerk(Db.Get().SkillPerks.ExosuitDurability) && x != Dupe("O") && x != Dupe("H"));
                    foreach (MinionIdentity who in new[] { np, m })
                    {
                        if (who == null) continue;
                        foreach (bool inRoom in new[] { true, false })
                        {
                            yield return PutDupe(who, inRoom ? M(RoomX(3) + 5, 5) : M(RoomX(3) + 2, 1), null);
                            Equipment eq = who.GetEquipment();
                            GameObject suit = Spawn("Atmo_Suit", Grid.PosToCell(who));
                            yield return Kit.Frames(2);
                            Equippable e = suit.GetComponent<Equippable>();
                            e.Assign(who.assignableProxy.Get());
                            eq.Equip(e);
                            Durability du = suit.GetComponent<Durability>();
                            float now = GameClock.Instance.GetTimeInCycles();
                            du.TimeEquipped = now - 1f;
                            float d0 = du.GetDurability();
                            float te0 = du.TimeEquipped;
                            Obj(inRoom ? "SL1" : "SLO").GetComponent<SuitLocker>().UnequipFrom(eq);
                            o.Append("  ").Append(who.GetProperName()).Append(" perk=").Append(who.GetComponent<MinionResume>().HasPerk(Db.Get().SkillPerks.ExosuitDurability)).Append(inRoom ? " Locker Room" : " outside").Append(": durability after one cycle worn ").Append(du.GetDurability().ToString("0.0000", Inv)).Append(" (equipped reading ").Append(d0.ToString("0.0000", Inv)).Append(")")
                                .Append(" TimeEquipped moved ").Append((du.TimeEquipped - te0).ToString("0.0000", Inv)).Append(" rate ").Append(K(du.durabilityLossPerCycle)).Append(" mod ").Append(K(du.difficultySettingMod)).Append(" room ").Append(RoomAt(Grid.PosToCell(who))).Append('\n');
                            Kill(suit);
                            yield return Kit.Frames(2);
                        }
                    }
                    break;
                }
                case "why":
                {
                    var types = new[] { MoreRooms.Museum, MoreRooms.Pantry, MoreRooms.Substation, MoreRooms.LockerRoom, MoreRooms.MudRoom, MoreRooms.Bathhouse, MoreRooms.Gym, MoreRooms.ServiceBay, MoreRooms.PrivateWashroom };
                    for (int i = 5; i < 9; i++)
                    {
                        Room room = Game.Instance.roomProber.GetCavityForCell(RoomCell(i)).room;
                        RoomType ty = types[i];
                        o.Append("  ").Append(RoomNames[i]).Append(" as ").Append(ty.Id).Append(": ").Append(ty.isSatisfactory(room)).Append(" primary=").Append(ty.primary_constraint.isSatisfied(room));
                        foreach (var c in ty.additional_constraints) o.Append(" | ").Append(c.name).Append("=").Append(c.isSatisfied(room));
                        o.Append('\n');
                    }
                    GameObject v = Obj("V5");
                    o.Append("  FlowerVase tags: Decoration=").Append(v.GetComponent<KPrefabID>().HasTag(GameTags.Decoration)).Append(" backwall at room5 ").Append(At(RoomCell(5), (int)ObjectLayer.Backwall) != null).Append('\n');
                    break;
                }
                case "poke":
                {
                    foreach (KPrefabID k in Components.BuildingCompletes.Items.Select(b => b.GetComponent<KPrefabID>()).Where(k => k != null && InLab(MR, Grid.PosToCell(k)) && k.PrefabID().Name != "ExteriorWall").ToList())
                        Game.Instance.roomProber.TriggerBuildingChangedEvent(Grid.PosToCell(k), k);
                    yield return Settle();
                    for (int i = 0; i < 9; i++) o.Append("  ").Append(RoomDesc(i)).Append('\n');
                    break;
                }
                case "rooms":
                {
                    // Status line of the key building in each room.
                    string[] keys = { "A0", "F1", "BA1", "SL1", "WB1", "SH1", "MG1", "OC", "FT" };
                    for (int i = 0; i < 9; i++)
                    {
                        o.Append("  ").Append(RoomNames[i]).Append(" ").Append(keys[i]).Append(": ").Append(string.Join(" | ", StatusTips(Obj(keys[i])))).Append('\n');
                        Room room = Game.Instance.roomProber.GetRoomOfGameObject(Obj(keys[i]));
                        if (room != null)
                            foreach (RoomConstraints.Constraint c in new[] { room.roomType.primary_constraint }.Concat(room.roomType.additional_constraints ?? new RoomConstraints.Constraint[0]))
                                o.Append("    criterion: ").Append(c.name).Append(" = ").Append(c.isSatisfied(room)).Append('\n');
                    }
                    break;
                }
                case "show":
                {
                    int i = int.Parse(p[2]);
                    string[] keys = { "A0", "F1", "BA1", "SL1", "WB1", "SH1", "MG1", "OC", "FT" };
                    if (ClusterManager.Instance.activeWorldId != MR.world) ClusterManager.Instance.SetActiveWorld(MR.world);
                    yield return Kit.Frames(3);
                    Kit.Select(Obj(keys[i]));
                    CameraController.Instance.SnapTo(new Vector3(MR.x + RoomX(i) + 4, MR.y + 5f, CameraController.Instance.transform.position.z), 9f);
                    yield return Kit.Frames(12);
                    break;
                }
                case "legend":
                {
                    if (ClusterManager.Instance.activeWorldId != MR.world) ClusterManager.Instance.SetActiveWorld(MR.world);
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(new Vector3(MR.x + MR.w / 2f, MR.y + 5f, CameraController.Instance.transform.position.z), 26f);
                    OverlayScreen.Instance.ToggleOverlay(OverlayModes.Rooms.ID);
                    yield return Kit.Frames(15);
                    var legend = new OverlayModes.Rooms().GetCustomLegendData();
                    o.Append("  legend (").Append(legend.Count).Append("): ").Append(string.Join(" | ", legend.Select(x => x.name.Split('\n')[0]))).Append('\n');
                    break;
                }
                case "museum":
                {
                    Effects fx = m.GetComponent<Effects>();
                    foreach (string id in FxIds) fx.Remove(id);
                    yield return EnterRoom(m, M(RoomX(0) + 7, 5), M(RoomX(0) + 3, 5));
                    o.Append("  walked into the Museum: ").Append(Fx(m)).Append('\n');
                    r.Check(fx.HasEffect("GravitasToolkit_RoomMuseum") && Mathf.Abs(fx.Get("GravitasToolkit_RoomMuseum").timeRemaining - 240f) < 5f, "Museum +5 for 0.4 cycles on passing");
                    AttributeModifier mod = fx.Get("GravitasToolkit_RoomMuseum")?.effect.SelfModifiers.FirstOrDefault();
                    r.Check(mod != null && mod.Value == 5f, "Museum morale value 5", mod == null ? "-" : K(mod.Value));
                    // A Park visit afterwards (Park effect, priority 0) does not replace it; a Nature Reserve does.
                    fx.Add("RoomPark", true);
                    o.Append("  then Park: ").Append(Fx(m)).Append('\n');
                    r.Check(fx.HasEffect("GravitasToolkit_RoomMuseum") && !fx.HasEffect("RoomPark"), "a Park bonus does not replace the Museum's");
                    fx.Add("RoomNatureReserve", true);
                    o.Append("  then Nature Reserve: ").Append(Fx(m)).Append('\n');
                    r.Check(!fx.HasEffect("GravitasToolkit_RoomMuseum") && fx.HasEffect("RoomNatureReserve"), "a Nature Reserve bonus replaces the Museum's");
                    fx.Remove("RoomNatureReserve");
                    // One masterpiece only: a Gallery.
                    Finish(Obj("A1"), ArtableStatuses.ArtableStatusType.LookingOkay);
                    yield return Settle();
                    o.Append("  one masterpiece: ").Append(RoomDesc(0)).Append('\n');
                    r.Equal("GravitasToolkit_Gallery", RoomAt(RoomCell(0)), "with one masterpiece it is a Gallery");
                    Finish(Obj("A1"), ArtableStatuses.ArtableStatusType.LookingGreat);
                    yield return Settle();
                    r.Equal("GravitasToolkit_Museum", RoomAt(RoomCell(0)), "Museum again");
                    break;
                }
                case "pantry":
                {
                    GameObject f1 = Obj("F1"), fo = Obj("FO");
                    foreach (GameObject f in new[] { f1, fo })
                    {
                        Storage st = f.GetComponent<Storage>();
                        if (st.items.Count == 0) { GameObject food = Spawn("BasicPlantFood", Grid.PosToCell(f)); food.GetComponent<PrimaryElement>().Units = 5f; st.Store(food, true); }
                    }
                    yield return RunFor(2.5f);
                    Func<GameObject, float> delta = f => { GameObject food = f.GetComponent<Storage>().items.First(x => x != null); return Db.Get().Amounts.Rot.Lookup(food).GetDelta(); };
                    float din = delta(f1), dout = delta(fo);
                    o.Append("  rot delta in Pantry fridge ").Append(din.ToString("0.0000", Inv)).Append(" /s, outside ").Append(dout.ToString("0.0000", Inv)).Append(" /s, ratio ").Append(K(din / dout)).Append("; status F1 [").Append(Status(f1)).Append("]\n");
                    r.Check(Mathf.Abs(din / dout - 0.85f) < 0.01f, "Pantry rot rate x0.85", K(din / dout));
                    o.Append("  WasteNot freshness filter on the Pantry fridge: ").Append(f1.GetComponent<GravitasToolkit.Features.FoodFreshnessFilter>() != null).Append('\n');
                    Kit.Select(f1);
                    yield return Kit.Frames(10);
                    var texts = Kit.SideScreens().SelectMany(s => Kit.Texts(s.gameObject)).Where(t => t.Contains("Freshness")).ToList();
                    o.Append("  side screen texts with 'Freshness': ").Append(string.Join(" / ", texts.ToArray())).Append('\n');
                    r.Check(texts.Count > 0, "WasteNot freshness slider still shown on a Pantry fridge");
                    Kit.Deselect();
                    GameObject sg = B("SG", "SpiceGrinder", 1, 3, o);
                    yield return Settle();
                    o.Append("  + Spice Grinder: ").Append(RoomDesc(1)).Append('\n');
                    GameObject cs = B("CS", "CookingStation", 1, 6, o);
                    yield return Settle();
                    o.Append("  + Electric Grill: ").Append(RoomDesc(1)).Append('\n');
                    r.Equal("Kitchen", RoomAt(RoomCell(1)), "fridges + Spice Grinder + Grill is a Kitchen");
                    Kill(sg);
                    yield return Settle();
                    o.Append("  fridges + Grill only: ").Append(RoomDesc(1)).Append('\n');
                    Kill(cs);
                    yield return Settle();
                    r.Equal("GravitasToolkit_Pantry", RoomAt(RoomCell(1)), "Pantry again");
                    break;
                }
                case "sub":
                {
                    Battery bin = Obj("BA1").GetComponent<Battery>(), bout = Obj("BAO").GetComponent<Battery>();
                    o.Append("  leak in Substation ").Append(K(bin.joulesLostPerSecond)).Append(" J/s, outside ").Append(K(bout.joulesLostPerSecond)).Append(" J/s; status [").Append(Status(bin.gameObject)).Append("]\n");
                    r.Check(Mathf.Abs(bin.joulesLostPerSecond / bout.joulesLostPerSecond - 0.5f) < 0.01f, "Substation battery leak halved");
                    GameObject gen = B("GEN", "Generator", 2, 5, o);
                    yield return Settle();
                    o.Append("  + Coal Generator: ").Append(RoomDesc(2)).Append(" leak ").Append(K(bin.joulesLostPerSecond)).Append('\n');
                    r.Check(RoomAt(RoomCell(2)) != "GravitasToolkit_Substation" && Mathf.Abs(bin.joulesLostPerSecond - bout.joulesLostPerSecond) < 0.001f, "a generator reverts it (leak back to normal)");
                    Kill(gen);
                    yield return Settle();
                    r.Equal("GravitasToolkit_Substation", RoomAt(RoomCell(2)), "Substation again");
                    break;
                }
                case "locker":
                {
                    Equipment eq = m.GetEquipment();
                    var resume = m.GetComponent<MinionResume>();
                    bool perk0 = resume.HasPerk(Db.Get().SkillPerks.ExosuitDurability);
                    o.Append("  ").Append(m.GetProperName()).Append(" has the Exosuit Durability perk: ").Append(perk0).Append("; difficulty mod via a test suit\n");
                    var results = new List<string>();
                    float[] loss = new float[4];
                    for (int c = 0; c < 4; c++)
                    {
                        bool inRoom = c % 2 == 0, perk = c >= 2;
                        if (perk && !resume.HasPerk(Db.Get().SkillPerks.ExosuitDurability)) resume.GrantSkill("ThermalSuits");
                        GameObject locker = Obj(inRoom ? "SL1" : "SLO");
                        yield return PutDupe(m, inRoom ? M(RoomX(3) + 5, 5) : M(RoomX(3) + 2, 1), null);
                        GameObject suit = Spawn("Atmo_Suit", Grid.PosToCell(m));
                        yield return Kit.Frames(2);
                        Equippable e = suit.GetComponent<Equippable>();
                        e.Assign(m.GetComponent<MinionIdentity>().assignableProxy.Get());
                        eq.Equip(e);
                        Durability du = suit.GetComponent<Durability>();
                        du.TimeEquipped = GameClock.Instance.GetTimeInCycles() - 1f;
                        float d0 = du.GetDurability();
                        locker.GetComponent<SuitLocker>().UnequipFrom(eq);
                        yield return Kit.Frames(2);
                        loss[c] = d0 - du.GetDurability();
                        results.Add((inRoom ? "Locker Room" : "outside") + (perk ? "+perk" : "") + " loss " + K(loss[c]) + " (room " + RoomAt(Grid.PosToCell(m)) + ")");
                        Kill(suit);
                    }
                    o.Append("  one cycle worn: ").Append(string.Join("; ", results.ToArray())).Append('\n');
                    r.Check(Mathf.Abs(loss[0] / loss[1] - 0.8f) < 0.01f, "Locker Room: 20% less durability loss", K(loss[0] / loss[1]));
                    r.Check(Mathf.Abs(loss[2] / loss[1] - 0.75f) < 0.01f && Mathf.Abs(loss[3] / loss[1] - 0.6f) < 0.01f, "perk alone x0.75, with the Locker Room x0.6 (multiplies)", K(loss[2] / loss[1]) + " / " + K(loss[3] / loss[1]));
                    break;
                }
                case "mud":
                {
                    var results = new List<string>();
                    float[] t = new float[4], water = new float[2];
                    string[] keys = { "WB1", "WBO", "OS", "OSO" };
                    for (int k = 0; k < 4; k++)
                    {
                        GameObject b = Obj(keys[k]);
                        bool inRoom = k % 2 == 0;
                        yield return PutDupe(m, inRoom ? M(RoomX(4) + 2, 5) : M(Grid.CellToXY(Grid.PosToCell(b)).x - MR.x + (k < 2 ? 2 : -2), 1), null);
                        Storage st = b.GetComponent<Storage>();
                        if (k < 2) { if (Mass(st, SimHashes.Water) < 20f) PutStore(st, SimHashes.Water, 20f); }
                        else { if (Mass(st, SimHashes.ChlorineGas) < 5f) PutStore(st, SimHashes.ChlorineGas, 5f); }
                        PrimaryElement pe = m.GetComponent<PrimaryElement>();
                        pe.AddDisease(Db.Get().Diseases.GetIndex(Db.Get().Diseases.FoodGerms.id), 10000, "test");
                        int g0 = pe.DiseaseCount;
                        float w0 = Mass(st, SimHashes.Water);
                        Workable w = k < 2 ? (Workable)b.GetComponent<HandSanitizer.Work>() : b.GetComponent<OreScrubber.Work>();
                        float eff = w.GetEfficiencyMultiplier(m.GetComponent<WorkerBase>());
                        t[k] = DoWork(m, w, 30f);
                        if (k < 2) water[k] = w0 - Mass(st, SimHashes.Water);
                        results.Add(keys[k] + " (" + (inRoom ? RoomAt(Grid.PosToCell(b)) : "corridor") + ") eff " + K(eff) + " time " + K(t[k]) + " s" + (k < 2 ? " water " + K(water[k]) + " kg germs " + g0 + "->" + pe.DiseaseCount : ""));
                        if (pe.DiseaseCount > 0) pe.ModifyDiseaseCount(-pe.DiseaseCount, "test");
                    }
                    o.Append("  ").Append(string.Join("\n  ", results.ToArray())).Append('\n');
                    o.Append("  status WB1 [").Append(Status(Obj("WB1"))).Append("]\n");
                    r.Check(Mathf.Abs(t[0] - 4f) <= 0.21f && Mathf.Abs(t[1] - 5f) <= 0.21f, "hand wash 5 s -> 4 s");
                    r.Check(Mathf.Abs(t[2] - 8.2f) <= 0.3f && Mathf.Abs(t[3] - 10.2f) <= 0.3f, "Ore Scrubber 10.2 s -> 8.2 s");
                    r.Check(Mathf.Abs(water[0] - water[1]) < 0.01f, "same water per wash", K(water[0]) + " vs " + K(water[1]));
                    // A toilet makes it a Latrine (or Miscellaneous).
                    Kill(Obj("WB2"));
                    yield return Kit.Frames(2);
                    GameObject oh2 = Build("Outhouse", M(RoomX(4) + 3, 5), o);
                    yield return Settle();
                    o.Append("  basin + Outhouse + scrubber: ").Append(RoomDesc(4)).Append('\n');
                    r.Check(RoomAt(RoomCell(4)) != "GravitasToolkit_MudRoom", "a toilet takes it out of Mud Room");
                    Kill(oh2);
                    yield return Settle();
                    // Decontamination Shower as the second wash station.
                    GameObject ds = Build("DecontaminationShower", M(RoomX(4) + 3, 5), o);
                    yield return Settle();
                    o.Append("  basin + Decontamination Shower + scrubber: ").Append(RoomDesc(4)).Append('\n');
                    Kill(ds);
                    Put("WB2", Build("WashBasin", M(RoomX(4) + 3, 5), o));
                    yield return Settle();
                    r.Equal("GravitasToolkit_MudRoom", RoomAt(RoomCell(4)), "Mud Room again");
                    break;
                }
                case "bath":
                {
                    Effects fx = m.GetComponent<Effects>();
                    foreach (string id in FxIds) fx.Remove(id);
                    yield return PutDupe(m, M(RoomX(5) + 2, 5), null);
                    GameObject sh = Obj("SH1");
                    m.GetSMI<HygieneMonitor.Instance>()?.SetDirtiness(1f);
                    Storage st = sh.GetComponent<Storage>();
                    if (Mass(st, SimHashes.Water) < 5f) PutStore(st, SimHashes.Water, 5f);
                    float t = DoWork(m, sh.GetComponent<Shower>(), 40f);
                    o.Append("  shower took ").Append(K(t)).Append(" s: ").Append(Fx(m)).Append("; status SH1 [").Append(Status(sh)).Append("]\n");
                    r.Check(fx.HasEffect("Showered") && fx.HasEffect("GravitasToolkit_RoomBathhouse") && Mathf.Abs(fx.Get("GravitasToolkit_RoomBathhouse").timeRemaining - 540f) < 5f, "after a shower: Showered and Bathhouse (0.9 cycles)");
                    AttributeModifier mod = fx.Get("GravitasToolkit_RoomBathhouse")?.effect.SelfModifiers.FirstOrDefault();
                    r.Check(mod != null && mod.Value == 2f, "Bathhouse +2", mod == null ? "-" : K(mod.Value));
                    GameObject wall = At(M(RoomX(5) + 7, 8), (int)ObjectLayer.Backwall);
                    Kill(wall);
                    yield return Settle();
                    o.Append("  one backwall cell missing: ").Append(RoomDesc(5)).Append('\n');
                    r.Check(RoomAt(RoomCell(5)) != "GravitasToolkit_Bathhouse", "without full backwall it is not a Bathhouse");
                    BuildingDef wd = Assets.GetBuildingDef("ExteriorWall");
                    wd.Build(M(RoomX(5) + 7, 8), Orientation.Neutral, null, wd.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: Now);
                    yield return Settle();
                    r.Equal("GravitasToolkit_Bathhouse", RoomAt(RoomCell(5)), "Bathhouse again");
                    break;
                }
                case "gym":
                {
                    m = Kit.Dupes().Where(IsStandard).Where(x => x != Dupe("O") && x != Dupe("H")).OrderBy(x => x.GetComponent<AttributeLevels>().GetLevel(Db.Get().Attributes.Athletics)).First();
                    o.Append("  gym tester ").Append(m.GetProperName()).Append(" Athletics level ").Append(m.GetComponent<AttributeLevels>().GetLevel(Db.Get().Attributes.Athletics)).Append('\n');
                    var levels = m.GetComponent<AttributeLevels>();
                    float[] xp = new float[2];
                    GameObject bg1 = Ensure("BG1", "Battery", M(RoomX(6) + 5, 5), o), bgo = Ensure("BGO", "Battery", M(RoomX(6) + 3, 1), o);
                    yield return DragAt("Wire", CellPath(Obj("MG1").GetComponent<Building>().GetPowerOutputCell(), Grid.PosToCell(bg1)));
                    yield return DragAt("Wire", CellPath(Obj("MGO").GetComponent<Building>().GetPowerOutputCell(), Grid.PosToCell(bgo)));
                    yield return Settle();
                    o.Append("  MG1 ").Append(Flags(Obj("MG1"))).Append(" room ").Append(RoomAt(RoomCell(6))).Append("; MGO ").Append(Flags(Obj("MGO"))).Append('\n');
                    for (int k = 0; k < 2; k++)
                    {
                        GameObject g = Obj(k == 0 ? "MG1" : "MGO");
                        yield return PutDupe(m, k == 0 ? M(RoomX(6) + 5, 5) : M(RoomX(6) + 3, 1), null);
                        float x0 = levels.GetAttributeLevel(Db.Get().Attributes.Athletics.Id).experience;
                        DoWork(m, g.GetComponent<ManualGenerator>(), 60f, restart: true);
                        xp[k] = levels.GetAttributeLevel(Db.Get().Attributes.Athletics.Id).experience - x0;
                    }
                    o.Append("  Athletics XP per 60 s of work: in Gym ").Append(K(xp[0])).Append(", outside ").Append(K(xp[1])).Append(", ratio ").Append(K(xp[0] / xp[1])).Append("; status MG1 [").Append(Status(Obj("MG1"))).Append("]\n");
                    r.Check(Mathf.Abs(xp[0] / xp[1] - 1.25f) < 0.02f, "Gym: Athletics experience x1.25");
                    break;
                }
                case "bay":
                {
                    MinionIdentity b = Dupe("B");
                    if (!r.Require(b != null, "a Bionic Duplicant")) break;
                    yield return PutDupe(b, M(RoomX(7) + 5, 5), o);
                    Effects fx = b.GetComponent<Effects>();
                    foreach (string id in FxIds) fx.Remove(id);
                    GameObject oc = Obj("OC");
                    PutStore(oc.GetComponent<Storage>(), SimHashes.CrudeOil, 100f);
                    float t = DoWork(b, oc.GetComponent<OilChangerWorkableUse>(), 60f);
                    o.Append("  lubricated (").Append(K(t)).Append(" s): ").Append(Fx(b)).Append('\n');
                    r.Check(fx.HasEffect("GravitasToolkit_RoomServiceBay") && Mathf.Abs(fx.Get("GravitasToolkit_RoomServiceBay").timeRemaining - 4800f) < 10f, "Service Bay +2 for 8 cycles after lubrication");
                    AttributeModifier mod = fx.Get("GravitasToolkit_RoomServiceBay")?.effect.SelfModifiers.FirstOrDefault();
                    r.Check(mod != null && mod.Value == 2f, "Service Bay +2", mod == null ? "-" : K(mod.Value));
                    GameObject ge = B("GE", "GunkEmptier", 7, 6, o);
                    yield return Settle();
                    o.Append("  + Gunk Extractor: ").Append(RoomDesc(7)).Append('\n');
                    r.Equal("GravitasToolkit_ServiceBay", RoomAt(RoomCell(7)), "a Gunk Extractor keeps it a Service Bay");
                    Kill(Obj("V7"));
                    yield return Settle();
                    o.Append("  without decor: ").Append(RoomDesc(7)).Append('\n');
                    Put("V7", Build("SmallSculpture", M(RoomX(7) + 4, 5), o)); Finish(Obj("V7"), ArtableStatuses.ArtableStatusType.LookingOkay);
                    Kill(ge);
                    yield return Settle();
                    r.Equal("GravitasToolkit_ServiceBay", RoomAt(RoomCell(7)), "Service Bay again");
                    yield return PutDupe(b, M(RoomX(7) + 6, 1), null);
                    break;
                }
                case "pw":
                {
                    Effects fx = m.GetComponent<Effects>();
                    foreach (string id in FxIds) fx.Remove(id);
                    fx.Add("RoomBathroom", true);
                    yield return PutDupe(m, M(RoomX(8) + 6, 5), null);
                    GameObject ft = Obj("FT");
                    Fill(Db.Get().Amounts.Bladder.Lookup(m), true);
                    o.Append("  before: ").Append(Fx(m)).Append(" toilet ").Append(Flags(ft)).Append('\n');
                    float t = DoWork(m, ft.GetComponent<ToiletWorkableUse>(), 30f);
                    o.Append("  used the Lavatory (").Append(K(t)).Append(" s): ").Append(Fx(m)).Append('\n');
                    r.Check(fx.HasEffect("GravitasToolkit_RoomPrivateWashroom") && !fx.HasEffect("RoomBathroom"), "real toilet use in a Private Washroom: +3 replaces +2");
                    AttributeModifier mod = fx.Get("GravitasToolkit_RoomPrivateWashroom")?.effect.SelfModifiers.FirstOrDefault();
                    r.Check(mod != null && mod.Value == 3f, "Private Washroom +3", mod == null ? "-" : K(mod.Value));
                    break;
                }
                case "diff":
                {
                    // Batch 13: every room of the colony with MoreRooms on, then off, then on; vanilla counts must match.
                    Func<Room, string> key = x => Grid.WorldIdx[Grid.XYToCell(x.cavity.minX, x.cavity.minY)] + "@" + x.cavity.minX + "," + x.cavity.minY + "#" + x.cavity.NumCells;
                    Func<Dictionary<string, string>> snap = () =>
                    {
                        var d = new Dictionary<string, string>();
                        foreach (Room x in Game.Instance.roomProber.rooms) d[key(x)] = x.roomType.Id;
                        return d;
                    };
                    var on1 = snap();
                    var contents = Game.Instance.roomProber.rooms.Where(x => x.roomType is MoreRooms.ModRoomType).ToDictionary(key, x => string.Join(",", x.buildings.Where(b => b != null).GroupBy(b => b.PrefabID().Name).Select(g => g.Key + (g.Count() > 1 ? "x" + g.Count() : ""))));
                    SetOpt("MoreRooms=false", null); yield return Kit.Frames(3);
                    var off = snap();
                    SetOpt("MoreRooms=true", null); yield return Kit.Frames(3);
                    var on2 = snap();
                    Func<Dictionary<string, string>, Dictionary<string, int>> count = d => d.Values.GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());
                    var cOn = count(on1); var cOff = count(off); var cOn2 = count(on2);
                    o.Append("  rooms on: ").Append(string.Join(" ", cOn.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value))).Append('\n');
                    o.Append("  rooms off: ").Append(string.Join(" ", cOff.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value))).Append('\n');
                    var badTypes = cOn.Keys.Concat(cOff.Keys).Distinct().Where(t => !t.StartsWith("GravitasToolkit_") && t != "Neutral" && (cOn.TryGetValue(t, out int a) ? a : 0) != (cOff.TryGetValue(t, out int b) ? b : 0)).ToList();
                    r.Check(badTypes.Count == 0, "every vanilla room type count identical with MoreRooms on and off", string.Join(",", badTypes));
                    int mod = cOn.Where(x => x.Key.StartsWith("GravitasToolkit_")).Sum(x => x.Value);
                    int neutralOn = cOn.TryGetValue("Neutral", out int n1) ? n1 : 0, neutralOff = cOff.TryGetValue("Neutral", out int n2) ? n2 : 0;
                    r.Check(neutralOff == neutralOn + mod, "Miscellaneous off = Miscellaneous on + mod rooms", neutralOff + " vs " + neutralOn + "+" + mod);
                    foreach (var kv in on1.Where(x => x.Value.StartsWith("GravitasToolkit_")))
                        o.Append("    ").Append(kv.Value).Append(" at w").Append(kv.Key).Append(" (off: ").Append(off.TryGetValue(kv.Key, out string ot) ? ot : "?").Append(") [").Append(contents.TryGetValue(kv.Key, out string cs) ? cs : "").Append("]\n");
                    var changedVanilla = on1.Where(x => !x.Value.StartsWith("GravitasToolkit_") && off.TryGetValue(x.Key, out string v) && v != x.Value).ToList();
                    r.Check(changedVanilla.Count == 0, "no vanilla-typed room changes type", string.Join(";", changedVanilla.Select(x => x.Key + ":" + x.Value)));
                    r.Check(on2.Count == on1.Count && on2.All(x => on1.TryGetValue(x.Key, out string v) && v == x.Value), "master back on: the same types as before");
                    break;
                }
                case "sbdefault":
                {
                    var fresh = new GravitasToolkit.Core.Options();
                    string cfgPath = Kit.GravitasToolkitConfig;
                    string cfg = File.Exists(cfgPath) ? File.ReadAllText(cfgPath) : "";
                    o.Append("  new Options().MoreRoomsServiceBay=").Append(fresh.MoreRoomsServiceBay).Append(" in memory=").Append(GetOpt("MoreRoomsServiceBay")).Append(" config key present=").Append(cfg.Contains("MoreRoomsServiceBay"))
                        .Append(" ServiceBay registered=").Append(MoreRooms.ServiceBay != null).Append(" enabled=").Append(MoreRooms.ServiceBay?.enabled).Append(" DLC3 in save=").Append(Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID)).Append('\n');
                    r.Check(fresh.MoreRoomsServiceBay && MoreRooms.ServiceBay != null && MoreRooms.ServiceBay.enabled, "Service Bay on by default (no config key) and registered");
                    break;
                }
                case "fridge":
                {
                    // fridge:<F1|FO>: select it (stays selected for a screenshot), list side screens and Freshness texts.
                    if (!r.Require(MR.x != 0 && Obj(p[2]) != null, "mr lab and fridge " + p[2])) yield break;
                    GameObject f = Obj(p[2]);
                    if (ClusterManager.Instance.activeWorldId != MR.world) ClusterManager.Instance.SetActiveWorld(MR.world);
                    Kit.Deselect();
                    yield return Kit.Frames(3);
                    Kit.Select(f);
                    CameraController.Instance.SnapTo(f.transform.position + new Vector3(0, 1f, 0), 6f);
                    yield return Kit.Frames(12);
                    Room room = Game.Instance.roomProber.GetRoomOfGameObject(f);
                    var screens = Kit.SideScreens().Select(s => s.GetType().Name + " \"" + s.GetTitle() + "\"").ToList();
                    var texts = Kit.SideScreens().SelectMany(s => Kit.Texts(s.gameObject)).Where(t => t.Contains("Freshness") || t.Contains("freshness")).ToList();
                    o.Append("  ").Append(p[2]).Append(" room=").Append(room?.roomType?.Id ?? "-").Append(" filter comp=").Append(f.GetComponent<GravitasToolkit.Features.FoodFreshnessFilter>() != null).Append(" pantry comp=").Append(f.GetComponent<MoreRooms.PantryStorage>() != null)
                        .Append("\n  side screens: ").Append(string.Join(" | ", screens.ToArray())).Append("\n  Freshness texts: ").Append(string.Join(" / ", texts.ToArray())).Append('\n');
                    r.Check(texts.Count > 0, p[2] + " (" + (room?.roomType?.Id ?? "-") + "): freshness control shown");
                    break;
                }
                case "galbig":
                {
                    // Batch 13 (b): a Gallery (two plain artworks) with two fridges, at 32 tiles and merged with room 3 (68 tiles).
                    if (!r.Require(MR.x != 0, "mr lab")) yield break;
                    foreach (int ri in new[] { 2, 3 })
                    {
                        CavityInfo cav = Game.Instance.roomProber.GetCavityForCell(RoomCell(ri));
                        if (cav != null) foreach (KPrefabID b in cav.buildings.ToList()) if (b != null && b.PrefabID().Name != "ExteriorWall") Kill(b.gameObject);
                    }
                    yield return Settle();
                    Finish(Build("SmallSculpture", M(RoomX(2), 5), null), ArtableStatuses.ArtableStatusType.LookingOkay);
                    Finish(Build("SmallSculpture", M(RoomX(2) + 2, 5), null), ArtableStatuses.ArtableStatusType.LookingOkay);
                    Build("Refrigerator", M(RoomX(2) + 4, 5), null); Build("Refrigerator", M(RoomX(2) + 6, 5), null);
                    yield return Settle();
                    Func<string> why = () =>
                    {
                        Room room = Game.Instance.roomProber.GetCavityForCell(RoomCell(2))?.room;
                        if (room == null) return "no room";
                        return "Gallery=" + MoreRooms.Gallery.isSatisfactory(room) + " Pantry=" + MoreRooms.Pantry.isSatisfactory(room) + " Museum=" + MoreRooms.Museum.isSatisfactory(room);
                    };
                    o.Append("  32 tiles, 2 artworks + 2 fridges: ").Append(RoomDesc(2)).Append(" | ").Append(why()).Append('\n');
                    SetOpt("MoreRoomsPantry=false", null); yield return Kit.Frames(3);
                    o.Append("    Pantry option off: ").Append(RoomAt(RoomCell(2))).Append('\n');
                    SetOpt("MoreRoomsPantry=true", null); yield return Kit.Frames(3);
                    // Open the wall column between rooms 2 and 3.
                    int wx = RoomX(2) + 8;
                    BuildingDef wall = Assets.GetBuildingDef("ExteriorWall");
                    for (int y = 5; y <= 8; y++)
                    {
                        SimMessages.ReplaceAndDisplaceElement(M(wx, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                    }
                    yield return RunFor(1f);
                    for (int y = 5; y <= 8; y++)
                        if (Grid.Objects[M(wx, y), (int)ObjectLayer.Backwall] == null) wall.Build(M(wx, y), Orientation.Neutral, null, wall.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: Now);
                    yield return Settle();
                    o.Append("  merged 2+3, 2 artworks + 2 fridges: ").Append(RoomDesc(2)).Append(" | ").Append(why()).Append('\n');
                    SetOpt("MoreRoomsPantry=false", null); yield return Kit.Frames(3);
                    o.Append("    Pantry option off: ").Append(RoomAt(RoomCell(2))).Append('\n');
                    SetOpt("MoreRoomsPantry=true", null); yield return Kit.Frames(3);
                    // Same merged room without the fridges: the Gallery's own size limit.
                    foreach (KPrefabID b in Game.Instance.roomProber.GetCavityForCell(RoomCell(2)).buildings.ToList()) if (b != null && b.PrefabID().Name == "Refrigerator") Kill(b.gameObject);
                    yield return Settle();
                    o.Append("  merged, artworks only: ").Append(RoomDesc(2)).Append(" | ").Append(why()).Append('\n');
                    break;
                }
                case "mixed":
                {
                    // Mixed rooms in the Substation room (2): clear it, build a mix, read the type.
                    var cases = new List<KeyValuePair<string, string[]>>
                    {
                        new KeyValuePair<string, string[]>("2 batteries + 2 fridges", new[] { "Battery@0", "Battery@2", "Refrigerator@4", "Refrigerator@5" }),
                        new KeyValuePair<string, string[]>("2 Manual Generators + 2 batteries + Flower Pot", new[] { "ManualGenerator@0", "Battery@3", "Battery@4", "SmallSculpture@6" }),
                        new KeyValuePair<string, string[]>("2 suit docks + checkpoint + 2 Wash Basins", new[] { "SuitLocker@0", "SuitLocker@1", "SuitMarker@2", "WashBasin@3", "WashBasin@5" }),
                        new KeyValuePair<string, string[]>("2 Wash Basins + 2 Showers + Flower Pot (backwalled)", new[] { "WashBasin@0", "Shower@2", "Shower@4", "SmallSculpture@7" }),
                        new KeyValuePair<string, string[]>("4 artworks (2 masterpieces) + 2 fridges", new[] { "SmallSculpture@0", "SmallSculpture@1", "SmallSculpture@2", "SmallSculpture@3", "Refrigerator@5", "Refrigerator@6" }),
                        new KeyValuePair<string, string[]>("2 Manual Generators + Flower Pot + Wash Basin + Wash Basin", new[] { "ManualGenerator@0", "ManualGenerator@2", "WashBasin@4", "WashBasin@6" }),
                        new KeyValuePair<string, string[]>("Lubrication Station + Flower Pot + Lavatory", new[] { "OilChanger@1", "SmallSculpture@3", "FlushToilet@5" }),
                        new KeyValuePair<string, string[]>("Lubrication Station + Gunk Extractor + Wash Basin (no decor)", new[] { "OilChanger@1", "GunkEmptier@4", "WashBasin@6" }),
                        new KeyValuePair<string, string[]>("Lubrication Station + Gunk Extractor + Flower Pot + Flower Pot", new[] { "OilChanger@1", "GunkEmptier@4", "SmallSculpture@6", "SmallSculpture@7" }),
                        new KeyValuePair<string, string[]>("Gunk Extractor + Wash Basin + Flower Pot (no Lubrication Station)", new[] { "GunkEmptier@1", "WashBasin@3", "SmallSculpture@6" }),
                        new KeyValuePair<string, string[]>("Gunk Extractor + Wash Sink + Flower Pot (backwalled)", new[] { "GunkEmptier@1", "WashSink@3", "SmallSculpture@6" }),
                        new KeyValuePair<string, string[]>("Lubrication Station + Outhouse + Flower Pot", new[] { "OilChanger@1", "Outhouse@3", "SmallSculpture@6" }),
                        new KeyValuePair<string, string[]>("2 fridges + Mess table",new[] { "Refrigerator@0", "Refrigerator@1", "DiningTable@4" }),
                    };
                    int ri = 2;
                    var keep = new HashSet<GameObject>();
                    foreach (var kv in cases)
                    {
                        CavityInfo cav = Game.Instance.roomProber.GetCavityForCell(RoomCell(ri));
                        foreach (KPrefabID b in cav.buildings.ToList()) if (b != null && b.PrefabID().Name != "ExteriorWall") Kill(b.gameObject);
                        yield return Settle();
                        int art = 0;
                        foreach (string spec in kv.Value)
                        {
                            string[] s = spec.Split('@');
                            GameObject go = Build(s[0], M(RoomX(ri) + int.Parse(s[1]), 5), null);
                            if (go != null && s[0] == "SmallSculpture") Finish(go, art++ < 2 ? ArtableStatuses.ArtableStatusType.LookingGreat : ArtableStatuses.ArtableStatusType.LookingOkay);
                            if (go == null) o.Append("  (could not build ").Append(spec).Append(")\n");
                        }
                        yield return Settle();
                        o.Append("  ").Append(kv.Key).Append(" -> ").Append(RoomDesc(ri));
                        SetOpt("MoreRoomsServiceBay=false", null); yield return Kit.Frames(2);
                        o.Append(" | Service Bay off: ").Append(RoomAt(RoomCell(ri)));
                        SetOpt("MoreRooms=false", null); yield return Kit.Frames(2);
                        o.Append(" | master off: ").Append(RoomAt(RoomCell(ri))).Append('\n');
                        SetOpt("MoreRooms=true", null); SetOpt("MoreRoomsServiceBay=true", null); yield return Kit.Frames(2);
                    }
                    // Back to the Substation set-up.
                    CavityInfo c2 = Game.Instance.roomProber.GetCavityForCell(RoomCell(ri));
                    foreach (KPrefabID b in c2.buildings.ToList()) if (b != null && b.PrefabID().Name != "ExteriorWall") Kill(b.gameObject);
                    yield return Kit.Frames(2);
                    Put("BA1", Build("Battery", M(RoomX(2), 5), null)); Put("BA2", Build("Battery", M(RoomX(2) + 2, 5), null));
                    yield return Settle();
                    o.Append("  restored: ").Append(RoomDesc(2)).Append('\n');
                    break;
                }
                case "opts":
                {
                    string[] opts = { "MoreRoomsMuseum", "MoreRoomsPantry", "MoreRoomsSubstation", "MoreRoomsLockerRoom", "MoreRoomsMudRoom", "MoreRoomsBathhouse", "MoreRoomsGym", "MoreRoomsServiceBay", "MoreRoomsPrivateWashroom" };
                    for (int i = 0; i < 9; i++)
                    {
                        string before = RoomAt(RoomCell(i));
                        SetOpt(opts[i] + "=false", null);
                        yield return Kit.Frames(2);
                        string off = RoomAt(RoomCell(i));
                        string status = i == 2 ? K(Obj("BA1").GetComponent<Battery>().joulesLostPerSecond) + " J/s" : "";
                        SetOpt(opts[i] + "=true", null);
                        yield return Kit.Frames(2);
                        string on = RoomAt(RoomCell(i));
                        o.Append("  ").Append(opts[i]).Append(": ").Append(before).Append(" -> off ").Append(off).Append(" ").Append(status).Append(" -> on ").Append(on).Append('\n');
                        r.Check(off != before && on == before, opts[i] + " switches its room off and on at run time");
                    }
                    SetOpt("MoreRoomsGallery=false", null); yield return Kit.Frames(2);
                    o.Append("  Gallery off: museum room ").Append(RoomAt(RoomCell(0))).Append('\n');
                    SetOpt("MoreRoomsGallery=true", null); yield return Kit.Frames(2);
                    SetOpt("MoreRooms=false", null);
                    yield return Kit.Frames(3);
                    o.Append("  master off: ").Append(string.Join(", ", Enumerable.Range(0, 9).Select(i => RoomAt(RoomCell(i))))).Append("; leak ").Append(K(Obj("BA1").GetComponent<Battery>().joulesLostPerSecond)).Append('\n');
                    r.Check(Enumerable.Range(0, 9).All(i => !RoomAt(RoomCell(i)).StartsWith("GravitasToolkit_")), "master off: no mod rooms");
                    SetOpt("MoreRooms=true", null);
                    yield return Kit.Frames(3);
                    o.Append("  master on: ").Append(string.Join(", ", Enumerable.Range(0, 9).Select(i => RoomAt(RoomCell(i))))).Append('\n');
                    r.Check(Enumerable.Range(0, 9).All(i => RoomAt(RoomCell(i)).StartsWith("GravitasToolkit_")), "master on: all back");
                    break;
                }
                case "fx":
                {
                    // Give M and B the new morale effects for the save (checked after load and without the mod).
                    Effects fx = m.GetComponent<Effects>();
                    foreach (string id in new[] { "GravitasToolkit_RoomMuseum", "GravitasToolkit_RoomBathhouse", "GravitasToolkit_RoomPrivateWashroom" }) fx.Add(id, true);
                    o.Append("  M: ").Append(Fx(m)).Append('\n');
                    MinionIdentity b = Dupe("B");
                    if (b != null) { b.GetComponent<Effects>().Add("GravitasToolkit_RoomServiceBay", true); o.Append("  B: ").Append(Fx(b)).Append('\n'); }
                    break;
                }
                case "post":
                {
                    for (int i = 0; i < 9; i++) o.Append("  ").Append(RoomDesc(i)).Append('\n');
                    o.Append("  M: ").Append(Fx(m)).Append('\n');
                    if (Dupe("B") != null) o.Append("  B: ").Append(Fx(Dupe("B"))).Append('\n');
                    r.Check(Enumerable.Range(0, 9).All(i => RoomAt(RoomCell(i)).StartsWith("GravitasToolkit_")), "rooms recognised after load");
                    r.Check(m.GetComponent<Effects>().HasEffect("GravitasToolkit_RoomMuseum"), "mod morale effect kept after load");
                    break;
                }
            }
        }
    }
}
