// Batch 7 (2026-11-18): RoverRecharge, RobotBoosters, RemoteWork, BatchStyles, rocket-interior Power Banks, leftovers
// (EfficientSupply loader + sweeper, MoreRooms legend). arg: ';'-separated steps. Cells are lab-relative x,y.
// Lab 64x12 carved in granite: L1 robot bay x1..40 y1..4 (sandstone dig block x36..40, granite at 37,1), ES bay x42..62 y1..4,
// L2 room A x1..9 y6..10 (controllers + operator), L2 room B x11..62 y6..10 (docks, crushers). State in %TEMP%\ToolkitProbe\b7lab.txt,
// objects by KPrefabID.InstanceID in b7obj.txt (survive save/load). Small sealed rooms (L2 room A, a grounded rocket
// interior) run out of oxygen within minutes of game time: refill (refill step) or keep runs short.
// Instant-built "plastic" buildings default to Solid Visco-Gel, which melts at once at 293 K: Build() swaps in Polypropylene.
//   find | carve | dupes | refill | run:<s> | opt:<Prop>=<v> | save:<name> | where
//   rr:spawn | rr:low:<pct> | rr:death | rr:works | rr:button | rr:redie | rr:decon | rr:opt | rr:presave | rr:post | rr:state
//   rb:spawn | rb:screen:<key> | rb:choose:<key>:<Booster|none> | rb:wait:<key>[:<s>] | rb:attrs:<key> | rb:perk:<key>:<perk>
//   rb:dig:<key>:<x,y>[/<x,y>..][:<s>] | rb:rail:<key> | rb:untick:<key> | rb:assign:<key> | rb:kill:<key> | rb:drain:<key>
//   rb:opt:<key> | rb:coexist:<key> | rb:spawnfly | rb:post
//   rw:build | rw:status | rw:range:<n> | rw:job:<C1|C2>[:<s>] | rw:follow | rw:autolink | rw:opt | rw:post
//   bs:list | bs:sel:<Prefab>[:room|:<i>] | bs:row | bs:skin:<facade|default> | bs:click:<all|room>[:ok|cancel] | bs:site | bs:locked
//   bs:copy | bs:opt | bs:record
//   rk:list | rk:make | rk:check:<world> | rk:build:<world>
//   es:loader:<s>:<topup>:<on|off> | es:sweep:<on|off> | mr:legend | smoke:<realSec>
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
    public static class B7Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static string StateFile => Path.Combine(Dir, "b7lab.txt");
        private static string ObjFile => Path.Combine(Dir, "b7obj.txt");
        private static string SaveDir => Kit.SaveDir;
        private const int W = 64, H = 12;
        private static int ox, oy, world;
        private static string[] dupeNames = new string[0];

        private static readonly int[][] Interiors =
        {
            new[] { 1, 1, 40, 4 }, new[] { 42, 1, 62, 4 }, new[] { 1, 6, 9, 10 }, new[] { 11, 6, 62, 10 },
        };

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B7 " + arg, o);
            if (File.Exists(StateFile)) LoadState();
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
                    case "dupes": e = Dupes(o, r); break;
                    case "refill": Refill(o); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "opt": SetOpt(p[1], o); break;
                    case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                    case "where": o.Append("  lab origin ").Append(ox).Append(',').Append(oy).Append(" world ").Append(world).Append(" dupes ").Append(string.Join("|", dupeNames)).Append('\n'); break;
                    case "rr": e = Rr(p, o, r); break;
                    case "rb": e = Rb(p, o, r); break;
                    case "rw": e = Rw(p, o, r); break;
                    case "bs": e = Bs(p, o, r); break;
                    case "rk": e = Rk(p, o, r); break;
                    case "es": e = Es(p, o, r); break;
                    case "mr": Legend(o); break;
                    case "smoke": e = Smoke(F(p[1]), o, r); break;
                    default: o.Append("  unknown step\n"); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        // ================================================================== lab, state, helpers

        private static void LoadState()
        {
            string[] t = File.ReadAllText(StateFile).Split(',');
            ox = int.Parse(t[0]); oy = int.Parse(t[1]); world = int.Parse(t[2]);
            dupeNames = t.Length > 3 && t[3].Length > 0 ? t[3].Split('|') : new string[0];
        }

        private static void SaveState() => File.WriteAllText(StateFile, ox + "," + oy + "," + world + "," + string.Join("|", dupeNames));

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

        private static int L(int x, int y) => Grid.XYToCell(ox + x, oy + y);
        private static int Rel(string xy) { string[] a = xy.Split(','); return L(int.Parse(a[0]), int.Parse(a[1])); }
        private static string XY(int cell) { Grid.CellToXY(cell, out int x, out int y); return (x - ox) + "," + (y - oy); }
        private static string XY(GameObject go) => go == null ? "-" : XY(Grid.PosToCell(go));
        private static float F(string s) => float.Parse(s, Inv);
        private static string K(float v) => v.ToString("0.##", Inv);
        private static float Now => GameClock.Instance.GetTime();

        private static bool InLab(int cell)
        {
            Grid.CellToXY(cell, out int x, out int y);
            return x >= ox && x < ox + W && y >= oy && y < oy + H;
        }

        private static bool InArea(int cell, int x0, int y0, int x1, int y1)
        {
            Grid.CellToXY(cell, out int x, out int y);
            x -= ox; y -= oy;
            return x >= x0 && x <= x1 && y >= y0 && y <= y1;
        }

        private static IEnumerator FindLab(StringBuilder o, Report r)
        {
            // The world with the most standard Duplicants; candidates nearest one of them, revealed before the final check (POI templates).
            var std = Kit.Dupes().Where(IsStandard).ToList();
            int w = std.GroupBy(m => m.GetMyWorldId()).OrderByDescending(g => g.Count()).First().Key;
            MinionIdentity d = std.Where(m => m.GetMyWorldId() == w).OrderBy(m => m.GetProperName()).First();
            WorldContainer wc = ClusterManager.Instance.GetWorld(w);
            Vector2I c0 = Grid.PosToXY(d.transform.position);
            int minX = (int)wc.minimumBounds.x + 3, minY = (int)wc.minimumBounds.y + 3, maxX = (int)wc.maximumBounds.x - 3 - W, maxY = (int)wc.maximumBounds.y - 3 - H;
            var cands = new List<Vector2I>();
            for (int y = minY; y <= maxY; y += 3)
                for (int x = minX; x <= maxX; x += 3)
                    cands.Add(new Vector2I(x, y));
            cands.Sort((a, b) => (Math.Abs(a.x + W / 2 - c0.x) + Math.Abs(a.y + H / 2 - c0.y)).CompareTo(Math.Abs(b.x + W / 2 - c0.x) + Math.Abs(b.y + H / 2 - c0.y)));
            int tried = 0;
            foreach (Vector2I c in cands)
            {
                if (!Fits(c.x, c.y, w)) continue;
                tried++;
                for (int y = c.y - 3; y < c.y + H + 3; y++)
                    for (int x = c.x - 3; x < c.x + W + 3; x++)
                        if (Grid.IsValidCell(Grid.XYToCell(x, y))) Grid.Reveal(Grid.XYToCell(x, y));
                yield return Kit.Frames(3);
                if (!Fits(c.x, c.y, w)) continue;
                ox = c.x; oy = c.y; world = w;
                dupeNames = std.Where(m => m.GetMyWorldId() == w).OrderBy(m => m.GetProperName()).Take(4).Select(m => m.GetProperName()).ToArray();
                SaveState();
                File.WriteAllText(ObjFile, "");
                o.Append("  lab origin ").Append(ox).Append(',').Append(oy).Append(" world ").Append(w).Append(" (").Append(tried).Append(" revealed) dupes ").Append(string.Join("|", dupeNames)).Append('\n');
                r.Check(dupeNames.Length == 4, "four standard Duplicants on the lab world");
                yield break;
            }
            r.Check(false, "lab place found");
        }

        private static bool IsStandard(MinionIdentity m) => m != null && Db.Get().Amounts.Calories.Lookup(m) != null && !m.HasTag(GameTags.Minions.Models.Bionic);

        private static bool Fits(int x0, int y0, int w)
        {
            for (int y = y0 - 1; y < y0 + H + 1; y++)
                for (int x = x0 - 1; x < x0 + W + 1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != w || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (l != (int)ObjectLayer.Pickupables && Grid.Objects[cell, l] != null) return false;
                }
            return true;
        }

        private static IEnumerator Carve(StringBuilder o, Report r)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    SimMessages.ReplaceAndDisplaceElement(L(x, y), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            foreach (int[] a in Interiors)
                for (int y = a[1]; y <= a[3]; y++)
                    for (int x = a[0]; x <= a[2]; x++)
                        SimMessages.ReplaceAndDisplaceElement(L(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
            for (int y = 1; y <= 4; y++)
                for (int x = 36; x <= 40; x++)
                    SimMessages.ReplaceAndDisplaceElement(L(x, y), x == 37 && y == 1 ? SimHashes.Granite : SimHashes.SandStone, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            for (int y = -3; y < H + 3; y++)
                for (int x = -3; x < W + 3; x++)
                    if (Grid.IsValidCell(L(x, y))) Grid.Reveal(L(x, y));
            int deleted = 0;
            foreach (Pickupable pk in Components.Pickupables.Items.ToList())
            {
                if (pk == null || pk.GetComponent<MinionIdentity>() != null) continue;
                if (InLab(Grid.PosToCell(pk))) { Util.KDestroyGameObject(pk.gameObject); deleted++; }
            }
            yield return RunFor(1.5f);
            // A lab at the top of an asteroid is in a Space zone: cells without a backwall are open to space and the
            // sim vents their gas (batch 7 lost Duplicants to this). Drywall behind every open cell, then air again.
            BuildingDef wall = Assets.GetBuildingDef("ExteriorWall");
            Tag[] wallMats = wall.DefaultElements().ToArray();
            foreach (int[] a in Interiors)
                for (int y = a[1]; y <= a[3]; y++)
                    for (int x = a[0]; x <= a[2]; x++)
                    {
                        if (Grid.Objects[L(x, y), (int)ObjectLayer.Backwall] == null)
                            wall.Build(L(x, y), Orientation.Neutral, null, wallMats, 293.15f, playsound: false, timeBuilt: Now);
                        if (!Grid.Solid[L(x, y)])
                            SimMessages.ReplaceElement(L(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.5f, 293f);
                    }
            yield return RunFor(1f);
            o.Append("  air at 5,2: ").Append(Grid.Element[L(5, 2)].id).Append(' ').Append(K(Grid.Mass[L(5, 2)])).Append(" kg\n");
            o.Append("  deleted ").Append(deleted).Append(" loose objects; hardness sandstone=").Append(Grid.Element[L(36, 2)].hardness).Append(" granite=").Append(Grid.Element[L(37, 1)].hardness).Append('\n');
            r.Check(Grid.Solid[L(0, 0)] && Grid.Solid[L(41, 2)] && Grid.Solid[L(10, 8)] && !Grid.Solid[L(5, 1)] && !Grid.Solid[L(50, 2)] && !Grid.Solid[L(5, 7)] && !Grid.Solid[L(30, 7)]
                && Grid.Element[L(36, 2)].id == SimHashes.SandStone && Grid.Element[L(37, 1)].id == SimHashes.Granite, "lab carved");
            CameraController.Instance.SnapTo(new Vector3(ox + W / 2, oy + H / 2, CameraController.Instance.transform.position.z), 22f);
        }

        private static MinionIdentity Dupe(int i) => Kit.Dupes().First(m => m.GetProperName() == dupeNames[i]);

        private static IEnumerator Dupes(StringBuilder o, Report r)
        {
            int[][] spots = { new[] { 3, 1 }, new[] { 4, 1 }, new[] { 60, 1 }, new[] { 8, 6 } };
            for (int i = 0; i < 4; i++) yield return PutDupe(i, L(spots[i][0], spots[i][1]), o);
        }

        private static IEnumerator PutDupe(int i, int cell, StringBuilder o)
        {
            MinionIdentity m = Dupe(i);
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
            ChoreConsumer cc = m.GetComponent<ChoreConsumer>();
            // Robots do the digging and building here; Duplicants deliver.
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Dig, false);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Build, false);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Hauling, true);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Storage, true);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Basekeeping, true);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.MachineOperating, true);
            cc.SetPersonalPriority(Db.Get().ChoreGroups.Hauling, 5);
            cc.SetPersonalPriority(Db.Get().ChoreGroups.Storage, 5);
            yield return Kit.Frames(3);
            o.Append("  ").Append(m.GetProperName()).Append(" at ").Append(XY(Grid.PosToCell(m))).Append('\n');
        }

        private static void FillDupe(MinionIdentity m)
        {
            Fill(Db.Get().Amounts.Calories.Lookup(m), true);
            Fill(Db.Get().Amounts.Stamina.Lookup(m), true);
            Fill(Db.Get().Amounts.Bladder.Lookup(m), false);
            Fill(Db.Get().Amounts.Stress.Lookup(m), false);
        }

        private static void Refill(StringBuilder o)
        {
            foreach (MinionIdentity m in Kit.Dupes().Where(x => dupeNames.Contains(x.GetProperName()))) FillDupe(m);
            o.Append("  refilled\n");
        }

        private static void Fill(AmountInstance a, bool max) { if (a != null) a.SetValue(max ? a.GetMax() : 0f); }

        private static IEnumerator RunFor(float gameSec, int speed = 2)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
            Kit.Unpause();
            yield return Kit.GameSeconds(gameSec, 280f);
            Kit.Pause();
        }

        /// <summary>Runs at full speed until cond, or maxGame game seconds, or 280 s real. ok[0] tells which.</summary>
        private static IEnumerator RunUntil(Func<bool> cond, float maxGame, bool[] ok, System.Action each = null)
        {
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            float t0 = Now, deadline = Time.realtimeSinceStartup + 280f;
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

        private static void SetOpt(string kv, StringBuilder o)
        {
            int eq = kv.IndexOf('=');
            string name = kv.Substring(0, eq), value = kv.Substring(eq + 1);
            var opts = GravitasToolkit.Core.Options.Instance;
            PropertyInfo pi = opts.GetType().GetProperty(name);
            pi.SetValue(opts, Convert.ChangeType(value, pi.PropertyType, Inv));
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            o.Append("  ").Append(name).Append(" = ").Append(pi.GetValue(opts)).Append('\n');
        }

        private static GameObject Build(string id, int cell, StringBuilder o, Orientation orient = Orientation.Neutral)
        {
            BuildingDef def = Assets.GetBuildingDef(id);
            string why = "";
            if (!def.IsValidPlaceLocation(null, cell, orient, out why)) { o.Append("  cannot place ").Append(id).Append(" at ").Append(XY(cell)).Append(": ").Append(why).Append('\n'); }
            Tag[] mats = def.DefaultElements().ToArray();
            if (mats.Length > 0 && mats[0] == SimHashes.SolidViscoGel.CreateTag()) mats[0] = SimHashes.Polypropylene.CreateTag();
            GameObject go = def.Build(cell, orient, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            o.Append("  built ").Append(id).Append(go == null ? " FAILED" : " at " + XY(cell)).Append('\n');
            return go;
        }

        private static void Ensure(string key, string id, int cell, StringBuilder o)
        {
            if (Obj(key) == null) Put(key, Build(id, cell, o));
        }

        private static GameObject Spawn(string id, int cell, Grid.SceneLayer layer = Grid.SceneLayer.Ore)
        {
            GameObject go = GameUtil.KInstantiate(Assets.GetPrefab(new Tag(id)), Grid.CellToPosCBC(cell, layer), layer);
            go.SetActive(true);
            return go;
        }

        private static GameObject SpawnKg(SimHashes el, int cell, float kg) =>
            ElementLoader.FindElementByHash(el).substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);

        private static List<Pickupable> Loose(int x0, int y0, int x1, int y1, string prefab = null)
        {
            var list = new List<Pickupable>();
            foreach (Pickupable pk in Components.Pickupables.Items)
            {
                if (pk == null || pk.storage != null || pk.GetComponent<MinionIdentity>() != null) continue;
                if (pk.HasTag(GameTags.Robot) || pk.GetComponent<RobotAi>() != null) continue;
                int cell = Grid.PosToCell(pk);
                if (!InLab(cell) || !InArea(cell, x0, y0, x1, y1)) continue;
                if (prefab != null && pk.PrefabID().Name != prefab) continue;
                list.Add(pk);
            }
            return list;
        }

        private static string Item(Pickupable pk) => pk.PrefabID().Name + " " + K(pk.PrimaryElement.Mass) + "kg@" + XY(Grid.PosToCell(pk));

        private static List<string> MenuButtons(GameObject go)
        {
            UserMenu um = Game.Instance.userMenu;
            um.buttons.Clear();
            go.Trigger((int)GameHashes.RefreshUserMenu);
            var list = um.buttons.OrderBy(kv => kv.Value).Select(kv => kv.Key.text + " {" + kv.Key.iconName + "} tip=\"" + (kv.Key.tooltipText ?? "").Replace("\n", " / ") + "\"").ToList();
            um.buttons.Clear();
            return list;
        }

        private static bool ClickMenu(GameObject go, string text)
        {
            UserMenu um = Game.Instance.userMenu;
            um.buttons.Clear();
            go.Trigger((int)GameHashes.RefreshUserMenu);
            var bi = um.buttons.Select(kv => kv.Key).FirstOrDefault(x => x.text == text);
            um.buttons.Clear();
            bi?.onClick();
            return bi != null;
        }

        /// <summary>Drags a utility through cells with the camera centred on them (details panel closed), in chunks that stay on screen.</summary>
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

        private static List<int> Line(int x0, int y0, int x1, int y1)
        {
            var list = new List<int>();
            int x = x0, y = y0;
            list.Add(L(x, y));
            while (x != x1) { x += Math.Sign(x1 - x); list.Add(L(x, y)); }
            while (y != y1) { y += Math.Sign(y1 - y); list.Add(L(x, y)); }
            return list;
        }

        private static List<int> Path2(int fromCell, int toCell)
        {
            Grid.CellToXY(fromCell, out int x0, out int y0); Grid.CellToXY(toCell, out int x1, out int y1);
            return Line(x0 - ox, y0 - oy, x1 - ox, y1 - oy);
        }

        private static string Flags(GameObject go)
        {
            Operational op = go.GetComponent<Operational>();
            if (op == null) return "no Operational";
            return "operational=" + op.IsOperational + " active=" + op.IsActive + (op.IsOperational ? "" : " missing=[" + string.Join(",", op.Flags.Where(kv => !kv.Value).Select(kv => kv.Key.Name)) + "]");
        }

        private static string Status(GameObject go) => string.Join(" | ", Kit.StatusItems(go));

        private static List<string> StatusTips(GameObject go)
        {
            var list = new List<string>();
            KSelectable sel = go.GetComponent<KSelectable>();
            StatusItemGroup g = sel == null ? null : sel.GetStatusItemGroup();
            if (g == null) return list;
            foreach (StatusItemGroup.Entry e in g)
                if (e.item.Id.StartsWith("GravitasToolkit")) list.Add(e.item.Id + ": " + ToolkitProbe.Ui.StripTags(e.GetName()) + " || " + ToolkitProbe.Ui.StripTags(e.item.GetTooltip(e.data)).Replace("\n", " / "));
            return list;
        }

        private static string Rect(Component c)
        {
            var rt = c.transform as RectTransform;
            if (rt == null) return "-";
            Vector3[] v = new Vector3[4];
            rt.GetWorldCorners(v);
            float x0 = v.Min(p => p.x), x1 = v.Max(p => p.x), y0 = v.Min(p => p.y), y1 = v.Max(p => p.y);
            return "x=" + K(x0) + " y=" + K(Screen.height - y1) + " w=" + K(x1 - x0) + " h=" + K(y1 - y0);
        }

        // ================================================================== robots

        private static AmountInstance Bat(GameObject robot)
        {
            string id = robot.PrefabID().Name;
            if (id == MorbRoverConfig.ID) return Db.Get().Amounts.InternalBioBattery.Lookup(robot);
            if (id == FetchDroneConfig.ID) return Db.Get().Amounts.InternalElectroBank.Lookup(robot);
            return Db.Get().Amounts.InternalChemicalBattery.Lookup(robot);
        }

        private static Storage BankSt(GameObject r) => r.GetComponents<Storage>().FirstOrDefault(s => s.storageID == RoverRecharge.BankStorageId);
        private static Storage BoostSt(GameObject r) => r.GetComponents<Storage>().FirstOrDefault(s => s.storageID == RobotBoosters.BoosterStorageId);
        private static string Items(Storage s) => s == null ? "none" : "[" + string.Join(",", s.items.Where(x => x != null).Select(x => x.PrefabID().Name)) + "]";
        private static bool Dead(GameObject r) => r.HasTag(GameTags.Dead);

        private static string Robot(string key)
        {
            GameObject r = Obj(key);
            if (r == null) return key + ": missing";
            var sb = new StringBuilder();
            AmountInstance b = Bat(r);
            sb.Append(key).Append(' ').Append(r.PrefabID().Name).Append(" @").Append(XY(r)).Append(" bat=").Append(b == null ? "-" : K(b.value) + "/" + K(b.GetMax()))
                .Append(" dead=").Append(Dead(r));
            var dm = r.GetSMI<DeathMonitor.Instance>();
            if (dm != null) sb.Append(" death=").Append(dm.GetCurrentState().name);
            var ai = r.GetSMI<RobotAi.Instance>();
            if (ai != null) sb.Append(" ai=").Append(ai.GetCurrentState().name);
            var bm = r.GetSMI<RobotBatteryMonitor.Instance>();
            if (bm != null) sb.Append(" batsm=").Append(bm.GetCurrentState().name);
            Storage[] sts = r.GetComponents<Storage>();
            sb.Append(" storages=").Append(sts.Length).Append(':').Append(string.Join(",", sts.Select(s => (s.storageID.IsValid ? s.storageID.Name : "carry") + Items(s))));
            var u = r.GetComponent<RoverPowerBankUser>();
            if (u != null) sb.Append(" delivery=").Append(u.deliveryEnabled).Append(" bankReq=").Append(u.fetchChore != null);
            var slot = r.GetComponent<RobotBoosterSlot>();
            if (slot != null) sb.Append(" chosen=").Append(slot.chosen.IsValid ? slot.chosen.Name : "-").Append(" installed=").Append(slot.Installed == null ? "-" : slot.Installed.PrefabID().Name).Append(" boostReq=").Append(slot.Requesting);
            Chore c = r.GetComponent<ChoreDriver>()?.GetCurrentChore();
            sb.Append(" chore=").Append(c == null ? "-" : c.choreType.Id);
            sb.Append(" status=[").Append(Status(r)).Append(']');
            return sb.ToString();
        }

        private static GameObject SpawnRobot(string prefab, int cell)
        {
            GameObject go = GameUtil.KInstantiate(Assets.GetPrefab(new Tag(prefab)), Grid.CellToPosCBC(cell, Grid.SceneLayer.Creatures), Grid.SceneLayer.Creatures);
            go.SetActive(true);
            return go;
        }

        private static string Attrs(GameObject r)
        {
            var at = r.GetAttributes();
            var sb = new StringBuilder();
            foreach (string id in new[] { "Digging", "Construction", "CarryAmount", "Athletics", "Machinery" })
            {
                var ai = at.Get(id);
                if (ai != null) sb.Append(id).Append('=').Append(K(ai.GetTotalValue())).Append(' ');
            }
            AmountInstance b = Bat(r);
            if (b != null) sb.Append("batDelta=").Append(K(b.GetDelta())).Append(' ');
            Dictionary<int, HashedString[]> perks = RobotBoosters.grantedPerks;
            if (perks.TryGetValue(r.GetComponent<KPrefabID>().InstanceID, out HashedString[] ps)) sb.Append("perks=").Append(ps.Length);
            return sb.ToString();
        }

        private static bool PerkCheck(GameObject r, string perkId)
        {
            var ctx = new Chore.Precondition.Context();
            ctx.consumerState = r.GetComponent<ChoreConsumer>().consumerState;
            return ChorePreconditions.instance.HasSkillPerk.fn(ref ctx, Db.Get().SkillPerks.Get(perkId));
        }

        private static IEnumerator Rr(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "spawn":
                {
                    GravitasToolkit.Core.Feature f = Kit.Feature("RoverRecharge");
                    r.Check(f != null && f.Active && !f.Broken, "RoverRecharge active", "dlc3=" + RoverRecharge.BanksAvailable);
                    GameObject rover = SpawnRobot("ScoutRover", L(10, 1));
                    Put("R1", rover);
                    Put("bankA", Spawn(SelfChargingElectrobankConfig.ID, L(12, 1)));
                    Spawn(ElectrobankConfig.ID, L(6, 1));
                    Spawn(DisposableElectrobankConfig.ID_METAL_ORE, L(7, 1));
                    yield return Kit.Frames(5);
                    Storage[] sts = rover.GetComponents<Storage>();
                    o.Append("  ").Append(Robot("R1")).Append('\n');
                    o.Append("  loose banks: ").Append(string.Join(", ", Loose(1, 1, 40, 4).Where(x => x.GetComponent<Electrobank>() != null).Select(x => Item(x) + " charge=" + K(x.GetComponent<Electrobank>().Charge)))).Append('\n');
                    r.Check(sts.Length == 3 && sts[0].storageID != RoverRecharge.BankStorageId && sts[0].storageID != RobotBoosters.BoosterStorageId &&sts[1].storageID == RoverRecharge.BankStorageId && sts[2].storageID == RobotBoosters.BoosterStorageId,
                        "Rover storages: carry, bank, booster (in that order)", string.Join(",", sts.Select(s => s.storageID.ToString())));
                    break;
                }
                case "low":
                {
                    GameObject rover = Obj("R1");
                    var user = rover.GetComponent<RoverPowerBankUser>();
                    AmountInstance bat = Bat(rover);
                    bat.SetValue(bat.GetMax() * F(p[2]) / 100f);
                    var before = Loose(1, 1, 40, 4).Where(x => x.GetComponent<Electrobank>() != null || x.PrefabID() == EmptyElectrobankConfig.ID).Select(Item).ToList();
                    o.Append("  battery set to ").Append(K(bat.value)).Append("; loose before: ").Append(string.Join(", ", before)).Append('\n');
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => user.fetchChore != null, 6f, ok);
                    r.Check(ok[0], "request opened within one 4 s check");
                    string st = Status(rover);
                    r.Check(st.Contains("Awaiting Power Bank"), "status Awaiting Power Bank", st);
                    o.Append("  request: ").Append(user.fetchChore?.choreType.Id).Append(" amount=").Append(user.fetchChore == null ? "-" : K(user.fetchChore.originalAmount)).Append(" tip=\"").Append(StatusTips(rover).FirstOrDefault()).Append("\"\n");
                    float prev = bat.value, jump = 0f, tJump = 0f, t0 = Now;
                    string carrier = null; bool robotFetched = false;
                    yield return RunUntil(() => jump > 0f, 150f, ok, () =>
                    {
                        float v = bat.value;
                        if (v > prev + 1000f && jump == 0f) { jump = v - prev; tJump = Now - t0; }
                        prev = v;
                        foreach (MinionIdentity m in Kit.Dupes().Where(m => m.GetMyWorldId() == world))
                            if (m.GetComponent<ChoreDriver>().GetCurrentChore() is FetchAreaChore fac && fac.smi.deliveries.Any(d => d.destination == BankSt(rover))) carrier = m.GetProperName();
                        foreach (GameObject rob in new[] { Obj("R1"), Obj("R2"), Obj("BB") })
                            if (rob != null && rob.GetComponent<ChoreDriver>()?.GetCurrentChore() is FetchAreaChore rf && rf.smi.deliveries.Any(d => d.destination == BankSt(rover))) robotFetched = true;
                    });
                    yield return RunFor(1f);
                    var after = Loose(1, 1, 40, 4).Where(x => x.GetComponent<Electrobank>() != null || x.PrefabID() == EmptyElectrobankConfig.ID).Select(Item).ToList();
                    o.Append("  delivered after ").Append(K(tJump)).Append(" game s by ").Append(carrier ?? "?").Append("; battery +").Append(K(jump)).Append(" now ").Append(K(bat.value)).Append('\n');
                    o.Append("  loose after: ").Append(string.Join(", ", after)).Append('\n');
                    r.Check(ok[0] && Mathf.Abs(jump - 120000f) < 50f, "battery rose by one bank (120 kJ)", K(jump));
                    r.Check(carrier != null && !robotFetched, "a Duplicant delivered it, no robot did", carrier);
                    r.Check(user.fetchChore == null && !Status(rover).Contains("Awaiting Power Bank") && BankSt(rover).items.Count == 0, "request closed, status gone, bank storage empty");
                    r.Check(Loose(1, 1, 40, 4, SelfChargingElectrobankConfig.ID).Count == 1, "atomic bank still on the floor");
                    o.Append("  ").Append(Robot("R1")).Append('\n');
                    break;
                }
                case "redecon":
                {
                    // After a revival, a second death must offer Deconstruct again.
                    GameObject rover = Obj(p.Length > 2 ? p[2] : "R1");
                    rover.GetComponent<RoverPowerBankUser>().SetDelivery(false);
                    Bat(rover).SetValue(0f);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => Dead(rover), 30f, ok);
                    yield return Kit.Frames(3);
                    o.Append("  menu: ").Append(string.Join(" ; ", MenuButtons(rover))).Append('\n');
                    r.Check(ok[0] && MenuButtons(rover).Any(s => s.StartsWith("Deconstruct")), "dead again: Deconstruct offered again");
                    break;
                }
                case "death":
                {
                    GameObject rover = Obj(p.Length > 2 ? p[2] : "R1");
                    var user = rover.GetComponent<RoverPowerBankUser>();
                    AmountInstance bat = Bat(rover);
                    if (!Loose(1, 1, 40, 4).Any(x => x.HasTag(GameTags.ChargedPortableBattery) && x.PrefabID() != SelfChargingElectrobankConfig.ID))
                        Spawn(ElectrobankConfig.ID, L(6, 1));
                    bat.SetValue(0f);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => Dead(rover), 30f, ok);
                    r.Check(ok[0], "Rover dies at 0");
                    o.Append("  dead: ").Append(Robot("R1")).Append("\n  menu: ").Append(string.Join(" ; ", MenuButtons(rover))).Append('\n');
                    r.Check(MenuButtons(rover).Any(s => s.StartsWith("Deconstruct")), "dead Rover offers Deconstruct");
                    float t0 = Now;
                    yield return RunUntil(() => !Dead(rover), 150f, ok);
                    r.Check(ok[0], "revived by a delivered bank", "after " + K(Now - t0) + " game s");
                    yield return RunFor(2f);
                    o.Append("  revived: ").Append(Robot("R1")).Append("\n  menu: ").Append(string.Join(" ; ", MenuButtons(rover))).Append('\n');
                    r.Check(bat.value > 110000f && bat.value <= 120000f, "battery holds the bank's charge", K(bat.value));
                    r.Check(!MenuButtons(rover).Any(s => s.StartsWith("Deconstruct")), "Deconstruct button gone");
                    var dm = rover.GetSMI<DeathMonitor.Instance>(); var ai = rover.GetSMI<RobotAi.Instance>();
                    r.Check(dm.IsInsideState(dm.sm.alive) && ai.IsInsideState(ai.sm.alive), "death monitor and robot AI alive");
                    break;
                }
                case "works":
                {
                    // The revived Rover walks to and digs a marked tile and builds a ladder (Duplicants here may not dig or build).
                    GameObject rover = Obj("R1");
                    int digCell = L(36, 1);
                    GameObject dig = DigTool.PlaceDig(digCell);
                    dig.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                    BuildingDef ladder = Assets.GetBuildingDef("Ladder");
                    Tag[] mats = ladder.DefaultElements().ToArray();
                    ClusterManager.Instance.SetActiveWorld(world);
                    GameObject site = ladder.TryPlace(null, Grid.CellToPosCBC(L(30, 1), ladder.SceneLayer), Orientation.Neutral, mats, (string)null);
                    site.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                    ElementLoader.GetElement(mats[0]).substance.SpawnResource(Grid.CellToPosCCC(L(28, 1), Grid.SceneLayer.Ore), ladder.Mass[0] + 20f, 293f, byte.MaxValue, 0);
                    string digger = null, builder = null; Vector3 start = rover.transform.position; float maxMove = 0f;
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => !Grid.Solid[digCell] && Grid.Objects[L(30, 1), (int)ObjectLayer.Building]?.GetComponent<BuildingComplete>() != null, 150f, ok, () =>
                    {
                        maxMove = Mathf.Max(maxMove, (rover.transform.position - start).magnitude);
                        Diggable d = dig == null ? null : dig.GetComponent<Diggable>();
                        if (d != null && d.worker != null) digger = d.worker.name;
                        Constructable c = site == null ? null : site.GetComponent<Constructable>();
                        if (c != null && c.worker != null) builder = c.worker.name;
                    });
                    o.Append("  walked up to ").Append(K(maxMove)).Append(" tiles; dug by ").Append(digger).Append("; built by ").Append(builder).Append('\n');
                    r.Check(ok[0] && digger == rover.name && builder == rover.name, "revived Rover walks, digs and builds", "ok=" + ok[0]);
                    break;
                }
                case "button":
                {
                    GameObject rover = Obj("R1");
                    var user = rover.GetComponent<RoverPowerBankUser>();
                    o.Append("  menu: ").Append(string.Join(" ; ", MenuButtons(rover))).Append('\n');
                    r.Check(ClickMenu(rover, "Disable Delivery") && !user.deliveryEnabled, "Disable Delivery button turns delivery off");
                    o.Append("  menu now: ").Append(string.Join(" ; ", MenuButtons(rover).Where(s => s.Contains("Delivery")))).Append('\n');
                    AmountInstance bat = Bat(rover);
                    bat.SetValue(bat.GetMax() * 0.1f);
                    yield return RunFor(6f);
                    r.Check(user.fetchChore == null, "no request while delivery is disabled");
                    r.Check(ClickMenu(rover, "Enable Delivery") && user.deliveryEnabled && user.fetchChore != null, "Enable Delivery requests at once");
                    // Back to a comfortable level; the request closes on the next check.
                    bat.SetValue(bat.GetMax() * 0.8f);
                    yield return RunFor(5f);
                    r.Check(user.fetchChore == null, "request closed above 20%");
                    break;
                }
                case "redie":
                {
                    GameObject rover = Obj("R1");
                    var user = rover.GetComponent<RoverPowerBankUser>();
                    ClickMenu(rover, "Disable Delivery");
                    Bat(rover).SetValue(0f);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => Dead(rover), 30f, ok);
                    r.Check(ok[0], "revived Rover dies again at 0");
                    yield return RunFor(5f);
                    r.Check(user.fetchChore == null && Dead(rover), "stays dead with delivery disabled");
                    o.Append("  ").Append(Robot("R1")).Append('\n');
                    break;
                }
                case "decon":
                {
                    GameObject rover = Obj("R1");
                    var user = rover.GetComponent<RoverPowerBankUser>();
                    var dc = rover.GetComponent<Deconstructable>();
                    r.Require(Dead(rover), "Rover is dead (run rr:redie)");
                    dc.QueueDeconstruction(true);
                    user.SetDelivery(true);
                    yield return Kit.Frames(2);
                    r.Check(dc.IsMarkedForDeconstruction() && user.fetchChore == null, "no request while marked for deconstruction");
                    dc.CancelDeconstruction();
                    user.Refresh();
                    r.Check(user.fetchChore != null, "request once deconstruction is cancelled");
                    o.Append("  ").Append(Robot("R1")).Append('\n');
                    break;
                }
                case "opt":
                {
                    GameObject rover = Obj("R1");
                    var user = rover.GetComponent<RoverPowerBankUser>();
                    bool had = user.fetchChore != null;
                    SetOpt("RoverRecharge=false", o);
                    yield return Kit.Frames(2);
                    r.Check(user.fetchChore == null && !Status(rover).Contains("Awaiting") && !MenuButtons(rover).Any(s => s.Contains("Delivery")), "option off: request, status and button gone", "had request " + had);
                    SetOpt("RoverRecharge=true", o);
                    yield return Kit.Frames(2);
                    r.Check(MenuButtons(rover).Any(s => s.Contains("Delivery")) && (user.fetchChore != null) == had, "option on: button and request back");
                    break;
                }
                case "disable":
                    r.Check(ClickMenu(Obj(p.Length > 2 ? p[2] : "R1"), "Disable Delivery"), "Disable Delivery clicked");
                    break;
                case "presave":
                {
                    // R2: dead and requesting (no bank left); R1: alive, delivery disabled. Values kept for rr:post.
                    foreach (Pickupable pk in Loose(1, 1, 40, 4).Where(x => x.HasTag(GameTags.ChargedPortableBattery) && x.PrefabID() != SelfChargingElectrobankConfig.ID)) Util.KDestroyGameObject(pk.gameObject);
                    GameObject r2 = Obj("R2");
                    if (r2 == null) { r2 = SpawnRobot("ScoutRover", L(5, 1)); Put("R2", r2); yield return Kit.Frames(3); }
                    Bat(r2).SetValue(0f);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => Dead(r2), 30f, ok);
                    yield return RunFor(5f);
                    GameObject r1 = Obj("R1");
                    r.Check(Dead(r2) && r2.GetComponent<RoverPowerBankUser>().fetchChore != null, "R2 dead and requesting");
                    r.Check(!Dead(r1) && !r1.GetComponent<RoverPowerBankUser>().deliveryEnabled, "R1 alive with delivery disabled");
                    File.WriteAllText(Path.Combine(Dir, "b7bat.txt"), K(Bat(r1).value) + "," + K(Now));
                    o.Append("  ").Append(Robot("R1")).Append("\n  ").Append(Robot("R2")).Append('\n');
                    break;
                }
                case "post":
                {
                    string[] saved = File.ReadAllText(Path.Combine(Dir, "b7bat.txt")).Split(',');
                    GameObject r1 = Obj("R1"), r2 = Obj("R2");
                    o.Append("  ").Append(Robot("R1")).Append("\n  ").Append(Robot("R2")).Append('\n');
                    o.Append("  R1 battery at save ").Append(saved[0]).Append(", after load ").Append(K(Bat(r1).value)).Append('\n');
                    yield return RunFor(5f);
                    r.Check(Dead(r2) && r2.GetComponent<RoverPowerBankUser>().fetchChore != null && Status(r2).Contains("Awaiting Power Bank"), "R2 dead and requesting again after load");
                    r.Check(!Dead(r1) && !r1.GetComponent<RoverPowerBankUser>().deliveryEnabled, "R1 alive, delivery still disabled after load");
                    break;
                }
                case "state":
                    foreach (string k in new[] { "R1", "R2", "BB", "FD" }) o.Append("  ").Append(Robot(k)).Append('\n');
                    o.Append("  loose: ").Append(string.Join(", ", Loose(1, 1, 40, 4).Select(Item))).Append('\n');
                    break;
            }
        }

        // ================================================================== boosters

        private static readonly string[] AllBoosters = { "Booster_Dig1", "Booster_Dig1", "Booster_Dig2", "Booster_Construct1", "Booster_Op2", "Booster_Carry1", "Booster_Suits1" };

        private static IEnumerator Rb(string[] p, StringBuilder o, Report r)
        {
            string key = p.Length > 2 ? p[2] : "R1";
            GameObject robot = Obj(key);
            RobotBoosterSlot slot = robot == null ? null : robot.GetComponent<RobotBoosterSlot>();
            switch (p[1])
            {
                case "spawn":
                {
                    GravitasToolkit.Core.Feature f = Kit.Feature("RobotBoosters");
                    r.Check(f != null && f.Active && !f.Broken, "RobotBoosters active", "content=" + RobotBoosters.ContentAvailable);
                    for (int i = 0; i < AllBoosters.Length; i++) Spawn(AllBoosters[i], L(13 + i, 1));
                    GameObject bb = SpawnRobot("MorbRover", L(20, 1));
                    Put("BB", bb);
                    yield return Kit.Frames(5);
                    foreach (string id in AllBoosters.Distinct())
                    {
                        BoosterEffect fx = RobotBoosters.GetEffect(new Tag(id));
                        o.Append("  ").Append(id).Append(": ").Append(fx == null ? "no effect" : fx.Name + " mass=" + K(fx.Mass) + " perks=" + string.Join(",", fx.PerkIds) + " mods=" + string.Join(",", fx.Modifiers.Select(m => m.AttributeId + "+" + K(m.Value)))).Append('\n');
                    }
                    o.Append("  ").Append(Robot("BB")).Append('\n');
                    r.Check(bb.GetComponents<Storage>().Count(s => s.storageID == RobotBoosters.BoosterStorageId) == 1 && BankSt(bb) == null, "Biobot: booster storage, no bank storage");
                    break;
                }
                case "spawnfly":
                {
                    GameObject fd = SpawnRobot("FetchDrone", L(25, 2));
                    Put("FD", fd);
                    yield return Kit.Frames(5);
                    o.Append("  ").Append(Robot("FD")).Append('\n');
                    break;
                }
                case "screen":
                {
                    Kit.Deselect();
                    yield return Kit.Frames(2);
                    Kit.Focus(robot, 7f);
                    Kit.Select(robot);
                    yield return Kit.Frames(6);
                    DetailsScreen.Instance.SelectSideScreenTab(DetailsScreen.SidescreenTabTypes.Config);
                    yield return Kit.Frames(8);
                    RobotBoosterSideScreen screen = RobotBoosterSideScreen.instance;
                    if (p.Length > 3 && p[3] == "activate" && screen != null) { foreach (var row in screen.rows) row.Value.SetActive(true); yield return Kit.Frames(4); }
                    bool shown = screen != null && screen.gameObject.activeInHierarchy;
                    if (screen != null) o.Append("  rows active: ").Append(screen.rows.Count(x => x.Value.activeInHierarchy)).Append('/').Append(screen.rows.Count).Append('\n');
                    o.Append("  side screens: ").Append(string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name + "\"" + s.GetTitle() + "\""))).Append('\n');
                    if (shown)
                    {
                        o.Append("  rect ").Append(Rect(screen)).Append("\n  texts: ").Append(string.Join(" || ", Kit.Texts(screen.gameObject)).Replace("\n", " / ")).Append('\n');
                        foreach (var row in screen.rows)
                        {
                            var refs = row.Value.GetComponent<HierarchyReferences>();
                            var tip = refs.GetReference<MultiToggle>("Toggle").GetComponent<ToolTip>();
                            o.Append("  row ").Append(row.Key.Name).Append(" state=").Append(refs.GetReference<MultiToggle>("Toggle").CurrentState)
                                .Append(" tip=\"").Append(tip == null ? "" : tip.GetMultiString(0).Replace("\n", " / ")).Append("\"\n");
                        }
                    }
                    r.Check(shown == (slot.Offered && !slot.IsDead), "booster list shown exactly when offered", "shown=" + shown);
                    break;
                }
                case "choose":
                {
                    Tag t = p[3] == "none" ? Tag.Invalid : new Tag(p[3]);
                    RobotBoosterSideScreen screen = RobotBoosterSideScreen.instance;
                    if (screen != null && screen.slot == slot && screen.gameObject.activeInHierarchy && t.IsValid)
                    {
                        var row = screen.rows.First(x => x.Key == t);
                        row.Value.GetComponent<HierarchyReferences>().GetReference<MultiToggle>("Toggle").onClick();
                        o.Append("  clicked the row\n");
                    }
                    else if (t.IsValid || slot.chosen.IsValid) slot.Choose(t.IsValid ? t : slot.chosen);
                    yield return Kit.Frames(3);
                    o.Append("  ").Append(Robot(key)).Append('\n');
                    break;
                }
                case "wait":
                {
                    float max = p.Length > 3 ? F(p[3]) : 150f;
                    bool[] ok = new bool[1];
                    string carrier = null; bool self = false; float t0 = Now;
                    Storage bst = BoostSt(robot);
                    var candidates = Components.Pickupables.Items.Where(x => x != null && x.PrefabID() == slot.chosen && InLab(Grid.PosToCell(x))).ToList();
                    yield return RunUntil(() => slot.Installed != null && slot.Installed.PrefabID() == slot.chosen, max, ok, () =>
                    {
                        foreach (Pickupable pk in candidates)
                            if (pk != null && pk.storage != null && pk.storage != bst)
                            {
                                carrier = pk.storage.gameObject.GetProperName();
                                if (pk.storage.gameObject == robot) self = true;
                            }
                        foreach (MinionIdentity m in Kit.Dupes().Where(m => m.GetMyWorldId() == world))
                            if (m.GetComponent<ChoreDriver>().GetCurrentChore() is FetchAreaChore fac && fac.smi.deliveries.Any(d => d.destination == bst)) carrier = m.GetProperName();
                        if (robot.GetComponent<ChoreDriver>()?.GetCurrentChore() is FetchAreaChore rf && rf.smi.deliveries.Any(d => d.destination == bst)) self = true;
                    });
                    yield return Kit.Frames(3);
                    o.Append("  installed after ").Append(K(Now - t0)).Append(" game s, carried by ").Append(carrier ?? "?").Append("\n  ").Append(Robot(key)).Append("\n  ").Append(Attrs(robot)).Append('\n');
                    foreach (string s in StatusTips(robot)) o.Append("  status ").Append(s).Append('\n');
                    r.Check(ok[0], "booster " + slot.chosen.Name + " installed in " + key);
                    r.Check(!self, "the robot never fetched its own booster");
                    r.Check(Status(robot).Contains("Booster: "), "status Booster: <name>");
                    break;
                }
                case "attrs":
                    o.Append("  ").Append(Attrs(robot)).Append("\n  ").Append(Robot(key)).Append('\n');
                    break;
                case "perk":
                    o.Append("  ").Append(key).Append(' ').Append(p[3]).Append(" = ").Append(PerkCheck(robot, p[3])).Append('\n');
                    break;
                case "dig":
                {
                    // Marks each cell in turn and times the work on it (from the robot starting to work to the tile gone).
                    float max = p.Length > 4 ? F(p[4]) : 90f;
                    foreach (string xy in p[3].Split('/'))
                    {
                        int cell = Rel(xy);
                        Element el = Grid.Element[cell];
                        GameObject dig = DigTool.PlaceDig(cell);
                        if (dig == null) { o.Append("  ").Append(xy).Append(": no dig marker\n"); continue; }
                        dig.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                        float tStart = -1f, tEnd = -1f; string who = null;
                        bool[] ok = new bool[1];
                        yield return RunUntil(() => !Grid.Solid[cell], max, ok, () =>
                        {
                            Diggable d = dig == null ? null : dig.GetComponent<Diggable>();
                            if (d != null && d.worker != null && tStart < 0f) { tStart = Now; who = d.worker.name; }
                        });
                        tEnd = Now;
                        o.Append("  dig ").Append(xy).Append(' ').Append(el.id).Append(" hardness ").Append(el.hardness).Append(ok[0] ? " dug by " + who + " in " + K(tEnd - tStart) + " game s of work" : " NOT dug in " + K(max) + " s (worker " + (who ?? "none") + ")").Append('\n');
                    }
                    break;
                }
                case "rail":
                {
                    BuildingDef def = Assets.GetBuildingDef("SolidConduit");
                    Tag[] mats = def.DefaultElements().ToArray();
                    ClusterManager.Instance.SetActiveWorld(world);
                    int cell = L(24, 2);
                    for (int rx = 24; rx < 34 && Grid.Objects[cell, (int)ObjectLayer.SolidConduit] != null; rx++) cell = L(rx, 2);
                    GameObject site = def.TryPlace(null, Grid.CellToPosCBC(cell, def.SceneLayer), Orientation.Neutral, mats, (string)null);
                    if (!r.Require(site != null, "rail site placed")) break;
                    site.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                    ElementLoader.GetElement(mats[0]).substance.SpawnResource(Grid.CellToPosCCC(L(23, 1), Grid.SceneLayer.Ore), def.Mass[0] + 50f, 293f, byte.MaxValue, 0);
                    o.Append("  ConveyorBuild perk check for ").Append(key).Append(": ").Append(PerkCheck(robot, "ConveyorBuild")).Append('\n');
                    string builder = null;
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => Grid.Objects[cell, (int)ObjectLayer.SolidConduit]?.GetComponent<BuildingComplete>() != null, 120f, ok, () =>
                    {
                        Constructable c = site == null ? null : site.GetComponent<Constructable>();
                        if (c != null && c.worker != null) builder = c.worker.name;
                    });
                    o.Append("  rail ").Append(ok[0] ? "built by " + builder : "not built").Append('\n');
                    r.Check(ok[0] && builder == robot.name, "robot with Advanced Construction builds a conveyor rail", builder);
                    break;
                }
                case "untick":
                {
                    GameObject was = slot.Installed;
                    slot.Choose(slot.chosen);
                    yield return Kit.Frames(3);
                    Pickupable pk = was == null ? null : was.GetComponent<Pickupable>();
                    float dist = was == null ? -1f : (was.transform.position - robot.transform.position).magnitude;
                    o.Append("  ").Append(Robot(key)).Append("\n  booster storage=").Append(pk?.storage == null ? "floor" : pk.storage.name).Append(" distance ").Append(K(dist)).Append('\n');
                    r.Check(was != null && pk.storage == null && dist < 1.5f && !slot.chosen.IsValid && !slot.Requesting, "unticked: booster dropped beside the robot, no request");
                    break;
                }
                case "assign":
                {
                    MinionIdentity bionic = Kit.Dupes().FirstOrDefault(m => m.HasTag(GameTags.Minions.Models.Bionic));
                    if (!r.Require(bionic != null && slot.Installed != null, "a Bionic Duplicant and an installed booster")) break;
                    GameObject b = slot.Installed;
                    var comp = b.GetComponent<BionicUpgradeComponent>();
                    if (bionic.GetMyWorldId() != world) { int prevW = bionic.GetMyWorldId(); bionic.GetComponent<ChoreDriver>().StopChore(); bionic.GetComponent<Navigator>().Stop(); bionic.transform.SetPosition(Grid.CellToPos(L(8, 1), CellAlignment.Bottom, Grid.SceneLayer.Move)); ClusterManager.Instance.MigrateMinion(bionic, world, prevW); bionic.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor); yield return Kit.Frames(3); o.Append("  moved ").Append(bionic.GetProperName()).Append(" into the robot bay\n"); }
                    Kit.Focus(bionic.gameObject, 8f); yield return Kit.Frames(3); Kit.Select(bionic.gameObject); yield return Kit.Frames(3); o.Append("  selected ").Append(Kit.Selected?.GetProperName()).Append(" slots ").Append(string.Join(",", bionic.GetSMI<BionicUpgradesMonitor.Instance>().upgradeComponentSlots.Select(s => (s.IsLocked ? "L" : "U") + (s.assignedUpgradeComponent == null ? "-" : s.assignedUpgradeComponent.PrefabID().Name)))).Append('\n'); var smiB = bionic.GetSMI<BionicUpgradesMonitor.Instance>(); if (smiB.GetFirstEmptyAvailableSlot() == null) { var first = smiB.upgradeComponentSlots.First(s => !s.IsLocked && s.assignedUpgradeComponent != null).assignedUpgradeComponent; o.Append("  freeing a slot: unassign ").Append(first.PrefabID().Name).Append('\n'); first.Unassign(); yield return Kit.Frames(3); } comp.Assign(bionic.assignableProxy.Get()); Kit.Deselect(); Kit.Focus(robot, 8f);
                    yield return Kit.Frames(3);
                    o.Append("  assigned to ").Append(bionic.GetProperName()).Append(" (world ").Append(bionic.GetMyWorldId()).Append(") assignee=").Append(comp.assignee?.GetProperName()).Append(" storage=").Append(b.GetComponent<Pickupable>().storage == null ? "floor" : "stored").Append("\n  ").Append(Robot(key)).Append('\n');
                    r.Check(slot.Installed == null && !slot.chosen.IsValid && !slot.Requesting && b.GetComponent<Pickupable>().storage == null, "assigning the installed booster to a Bionic releases it, no new request");
                    comp.Unassign();
                    yield return Kit.Frames(2);
                    break;
                }
                case "kill":
                {
                    GameObject b = slot.Installed;
                    Bat(robot).SetValue(0f);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => Dead(robot), 30f, ok);
                    yield return Kit.Frames(3);
                    o.Append("  ").Append(Robot(key)).Append(" booster ").Append(b == null ? "-" : b.GetComponent<Pickupable>().storage == null ? "on the floor" : "stored").Append('\n');
                    r.Check(ok[0] && b != null && b.GetComponent<Pickupable>().storage == null && slot.Installed == null, "robot death drops the booster");
                    break;
                }
                case "drain":
                {
                    AmountInstance bat = Bat(robot);
                    float d0 = bat.GetDelta();
                    SetOpt("RobotBoostersBatteryDrain=25", o);
                    yield return Kit.Frames(2);
                    float d25 = bat.GetDelta();
                    o.Append("  ").Append(key).Append(" installed=").Append(slot.Installed?.PrefabID().Name).Append(" delta at 0%: ").Append(K(d0)).Append(" J/s, at 25%: ").Append(K(d25)).Append(" J/s\n");
                    RobotBoosterSideScreen screen = RobotBoosterSideScreen.instance;
                    if (screen != null && screen.slot == slot) o.Append("  tip: ").Append(StatusTips(robot).FirstOrDefault()).Append('\n');
                    SetOpt("RobotBoostersBatteryDrain=0", o);
                    yield return Kit.Frames(2);
                    r.Check(Mathf.Abs(d25 / d0 - 1.25f) < 0.01f && Mathf.Abs(bat.GetDelta() - d0) < 0.01f, "battery drain +25% with the option at 25, back at 0", K(d0) + " -> " + K(d25));
                    break;
                }
                case "opt":
                {
                    string before = Attrs(robot);
                    GameObject b = slot.Installed;
                    SetOpt("RobotBoosters=false", o);
                    yield return Kit.Frames(3);
                    string off = Attrs(robot);
                    bool listOff = !(RobotBoosterSideScreen.instance?.IsValidForTarget(robot) ?? false);
                    o.Append("  on: ").Append(before).Append("\n  off: ").Append(off).Append(" status=[").Append(Status(robot)).Append("] list valid=").Append(!listOff).Append('\n');
                    r.Check(b != null && BoostSt(robot).items.Contains(b) && listOff && !Status(robot).Contains("Booster") && !off.Contains("perks"), "option off: booster kept inside, bonuses, perks, status and list gone");
                    SetOpt("RobotBoosters=true", o);
                    yield return Kit.Frames(3);
                    r.Check(Attrs(robot) == before, "option on: bonuses back", Attrs(robot));
                    break;
                }
                case "coexist":
                {
                    // A boosted Rover gets a Power Bank: each item ends up in its own storage.
                    var user = robot.GetComponent<RoverPowerBankUser>();
                    if (!user.deliveryEnabled) user.SetDelivery(true);
                    if (!Loose(1, 1, 40, 4).Any(x => x.HasTag(GameTags.ChargedPortableBattery) && x.PrefabID() != SelfChargingElectrobankConfig.ID)) Spawn(ElectrobankConfig.ID, L(6, 1));
                    AmountInstance bat = Bat(robot);
                    bat.SetValue(bat.GetMax() * 0.15f);
                    float v0 = bat.value;
                    bool[] ok = new bool[1];
                    bool mixed = false;
                    yield return RunUntil(() => bat.value > v0 + 50000f, 150f, ok, () =>
                    {
                        if (BankSt(robot).items.Any(x => x != null && x.GetComponent<BionicUpgradeComponent>() != null) || BoostSt(robot).items.Any(x => x != null && x.GetComponent<Electrobank>() != null)) mixed = true;
                    });
                    yield return Kit.Frames(3);
                    o.Append("  ").Append(Robot(key)).Append('\n');
                    r.Check(ok[0] && !mixed && slot.Installed != null && BoostSt(robot).items.Count == 1 && BankSt(robot).items.Count == 0, "bank delivered to a boosted Rover; storages kept apart");
                    break;
                }
                case "post":
                    foreach (string k in new[] { "R1", "R2", "BB" })
                    {
                        GameObject g = Obj(k);
                        if (g == null) continue;
                        var s = g.GetComponent<RobotBoosterSlot>();
                        o.Append("  ").Append(Robot(k)).Append("\n  ").Append(Attrs(g)).Append('\n');
                        if (s.chosen.IsValid) r.Check(s.Installed != null && BoostSt(g).items.Contains(s.Installed) && s.Installed.GetComponent<Pickupable>().storage == BoostSt(g), k + ": booster back in its storage after load");
                    }
                    o.Append("  loose boosters: ").Append(string.Join(", ", Loose(1, 1, 40, 4).Where(x => x.GetComponent<BionicUpgradeComponent>() != null).Select(Item))).Append('\n');
                    break;
            }
        }

        // ================================================================== remote work

        private static GameObject At(int cell, int layer = 1) => Grid.Objects[cell, layer];

        private static Element Lube() => ElementLoader.elements.Where(e => e.IsLiquid && e.HasTag(GameTags.LubricatingOil)).OrderBy(e => e.id == SimHashes.PhytoOil ? 0 : 1).FirstOrDefault();

        private static void FeedPipes()
        {
            Element lube = Lube();
            foreach (string k in new[] { "D1", "D2" })
            {
                GameObject d = Obj(k);
                if (d == null) continue;
                int inCell = Grid.CellAbove(d.GetComponent<Building>().GetUtilityInputCell());
                var flow = Game.Instance.liquidConduitFlow;
                if (flow.GetContents(inCell).mass < 5f) flow.AddElement(inCell, lube.id, 10f, 293f, byte.MaxValue, 0);
                int outCell = d.GetComponent<Building>().GetUtilityOutputCell();
                foreach (int c in new[] { outCell, Grid.CellRight(outCell) })
                    if (flow.GetContents(c).mass > 0f) flow.RemoveElement(c, flow.GetContents(c).mass);
            }
        }

        /// <summary>Queues n crusher orders and puts their sandstone straight in (nobody can fetch it in room B).</summary>
        private static void Queue(ComplexFabricator fab, int n)
        {
            ComplexRecipe rc = CrushRecipe(fab);
            fab.SetRecipeQueueCount(rc, n);
            float need = rc.ingredients[0].amount * n - fab.inStorage.GetAmountAvailable(SimHashes.SandStone.CreateTag());
            if (need > 0f) fab.inStorage.Store(SpawnKg(SimHashes.SandStone, Grid.PosToCell(fab), need), true);
        }

        private static ComplexRecipe CrushRecipe(ComplexFabricator fab) =>
            fab.GetRecipes().First(rc => rc.ingredients.Length == 1 && rc.ingredients[0].material == SimHashes.SandStone.CreateTag());

        private static string Dock(string k)
        {
            GameObject d = Obj(k);
            if (d == null) return k + ": missing";
            var dock = d.GetComponent<RemoteWorkerDock>();
            var rv = d.GetComponent<RangeVisualizer>();
            var ec = d.GetComponent<EnergyConsumer>();
            return k + " \"" + d.GetProperName() + "\" @" + XY(d) + " providers=" + dock.providers.Count + "[" + string.Join(",", dock.providers.Select(x => (x as Component)?.gameObject.GetProperName() + "@" + XY((x as Component)?.gameObject))) + "]"
                + " range=" + rv.RangeMin.x + ".." + rv.RangeMax.x + " worker=" + (dock.RemoteWorker != null) + " " + Flags(d) + " W=" + K(ec.WattsUsed) + " terminal=" + (dock.terminal == null ? "-" : dock.terminal.name);
        }

        private static string Term(string k)
        {
            GameObject t = Obj(k);
            if (t == null) return k + ": missing";
            var term = t.GetComponent<RemoteWorkTerminal>();
            var link = t.GetComponent<RemoteWork.TerminalLink>();
            return k + " @" + XY(t) + " dock=" + (term.CurrentDock == null ? "none" : term.CurrentDock.GetProperName()) + " home=" + (link?.Home == null ? "none" : link.Home.GetProperName()) + " unlinked=" + link?.unlinkedByPlayer
                + " worker=" + (term.worker == null ? "-" : term.worker.name) + " " + Flags(t) + " W=" + K(t.GetComponent<EnergyConsumer>().WattsUsed) + " databank=" + K(t.GetComponent<Storage>().MassStored());
        }

        private static IEnumerator Rw(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "build":
                {
                    GravitasToolkit.Core.Feature f = Kit.Feature("RemoteWork");
                    r.Check(f != null && f.Active && !f.Broken, "RemoteWork active");
                    Ensure("GA", "DevGenerator", L(1, 10), o);
                    Ensure("GB", "DevGenerator", L(11, 10), o);
                    Ensure("D1", "RemoteWorkerDock", L(12, 6), o);
                    Ensure("D2", "RemoteWorkerDock", L(52, 6), o);
                    Ensure("C1", "RockCrusher", L(30, 6), o);
                    Ensure("C2", "RockCrusher", L(60, 6), o);
                    Ensure("T", "RemoteWorkTerminal", L(3, 6), o);
                    yield return Kit.Frames(5);
                    foreach (string k in new[] { "D1", "D2" })
                    {
                        Building b = Obj(k).GetComponent<Building>();
                        int inCell = b.GetUtilityInputCell(), outCell = b.GetUtilityOutputCell();
                        yield return DragAt("LiquidConduit", new List<int> { inCell, Grid.CellAbove(inCell) });
                        yield return DragAt("LiquidConduit", new List<int> { outCell, Grid.CellRight(outCell) });
                    }
                    yield return DragAt("Wire", Line(1, 10, 3, 10).Concat(Path2(L(3, 10), Obj("T").GetComponent<Building>().GetPowerInputCell()).Skip(1)).ToList());
                    yield return DragAt("Wire", Line(11, 10, 62, 10));
                    foreach (string k in new[] { "D1", "D2", "C1", "C2" })
                    {
                        int pc = Obj(k).GetComponent<Building>().GetPowerInputCell();
                        Grid.CellToXY(pc, out int px, out int py);
                        yield return DragAt("Wire", Line(px - ox, 10, px - ox, py - oy));
                    }
                    Element lube = Lube();
                    o.Append("  lubricant element ").Append(lube?.id).Append('\n');
                    foreach (string k in new[] { "D1", "D2" })
                    {
                        Storage st = Obj(k).GetComponent<Storage>();
                        st.Store(lube.substance.SpawnResource(Obj(k).transform.position, 50f, 293f, byte.MaxValue, 0), true);
                        st.Store(SpawnKg(SimHashes.Steel, Grid.PosToCell(Obj(k)), 200f), true);
                    }
                    GameObject bank = Spawn(DatabankHelper.ID, Grid.PosToCell(Obj("T")));
                    bank.GetComponent<PrimaryElement>().Units = 10f;
                    Obj("T").GetComponent<Storage>().Store(bank, true);
                    foreach (string k in new[] { "C1", "C2" })
                        Obj(k).GetComponent<ComplexFabricator>().inStorage.Store(SpawnKg(SimHashes.SandStone, Grid.PosToCell(Obj(k)), 1000f), true);
                    Obj("T").GetComponent<RemoteWorkTerminal>().FutureDock = Obj("D1").GetComponent<RemoteWorkerDock>();
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => Obj("D1").GetComponent<RemoteWorkerDock>().RemoteWorker != null && Obj("D2").GetComponent<RemoteWorkerDock>().RemoteWorker != null, 20f, ok, FeedPipes);
                    yield return RunFor(3f);
                    FeedPipes();
                    foreach (string k in new[] { "D1", "D2" }) o.Append("  ").Append(Dock(k)).Append('\n');
                    foreach (string k in new[] { "C1", "C2" }) o.Append("  ").Append(k).Append(" @").Append(XY(Obj(k))).Append(" work cell ").Append(XY(Obj(k).GetComponent<IRemoteDockWorkTarget>().Approachable.GetCell())).Append(' ').Append(Flags(Obj(k))).Append('\n');
                    o.Append("  ").Append(Term("T")).Append('\n');
                    r.Check(ok[0], "both docks made their Remote Worker");
                    r.Check(Obj("D1").GetComponent<Operational>().IsOperational && Obj("D2").GetComponent<Operational>().IsOperational && Obj("T").GetComponent<Operational>().IsOperational, "docks and controller operational");
                    break;
                }
                case "status":
                    foreach (string k in new[] { "D1", "D2" }) { o.Append("  ").Append(Dock(k)).Append('\n'); foreach (string s in StatusTips(Obj(k))) o.Append("    ").Append(s).Append('\n'); }
                    foreach (string k in new[] { "T", "T2" }) { if (Obj(k) == null) continue; o.Append("  ").Append(Term(k)).Append('\n'); foreach (string s in StatusTips(Obj(k))) o.Append("    ").Append(s).Append('\n'); }
                    break;
                case "range":
                {
                    SetOpt("RemoteWorkRange=" + p[2], o);
                    yield return Kit.Frames(2);
                    var dock = Obj("D1").GetComponent<RemoteWorkerDock>();
                    o.Append("  ").Append(Dock("D1")).Append('\n');
                    foreach (string s in StatusTips(Obj("D1"))) o.Append("    ").Append(s).Append('\n');
                    int n = int.Parse(p[2]);
                    bool hasC1 = dock.providers.Any(x => (x as Component)?.gameObject == Obj("C1"));
                    var rv = Obj("D1").GetComponent<RangeVisualizer>();
                    r.Check(hasC1 == (n >= 18) && rv.RangeMax.x == n && rv.RangeMin.x == -n, "range " + n + ": crusher at 18 tiles " + (n >= 18 ? "in" : "out of") + " reach, display -" + n + ".." + n);
                    break;
                }
                case "job":
                {
                    // Queues one crusher order and follows it to the end: who works, how far the robot walks, power, databanks, operator experience.
                    GameObject c = Obj(p[2]);
                    float max = p.Length > 3 ? F(p[3]) : 200f;
                    var fab = c.GetComponent<ComplexFabricator>();
                    ComplexRecipe rc = CrushRecipe(fab);
                    var term = Obj("T").GetComponent<RemoteWorkTerminal>();
                    MinionIdentity op = Dupe(3);
                    var resume = op.GetComponent<MinionResume>();
                    var levels = op.GetComponent<AttributeLevels>();
                    float xp0 = resume.TotalExperienceGained, ax0 = levels.GetAttributeLevel("Machinery").experience;
                    float bank0 = Obj("T").GetComponent<Storage>().MassStored();
                    float out0 = fab.outStorage.MassStored() + Loose(11, 6, 62, 10).Where(x => x.PrefabID() == SimHashes.Sand.CreateTag()).Sum(x => x.PrimaryElement.Mass);
                    Queue(fab, 1);
                    float t0 = Now, maxDx = 0f, termW = 0f, dockW = 0f, fabW = 0f;
                    bool worked = false, termActive = false, dockActive = false;
                    string robotChore = null, opName = null, docks = "";
                    RemoteWorkerDock lastDock = term.CurrentDock;
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => worked && fab.GetRecipeQueueCount(rc) == 0 && !Obj("D1").GetComponent<RemoteWorkerDock>().RemoteWorker.ActivelyWorking
                        && (Obj("D2") == null || !Obj("D2").GetComponent<RemoteWorkerDock>().RemoteWorker.ActivelyWorking) && term.worker == null, max, ok, () =>
                    {
                        FeedPipes();
                        foreach (string dk in new[] { "D1", "D2" })
                        {
                            var dock = Obj(dk).GetComponent<RemoteWorkerDock>();
                            if (dock.RemoteWorker == null) continue;
                            if (dock.RemoteWorker.ActivelyWorking) { worked = true; robotChore = dk + ":" + dock.RemoteWorker.GetComponent<ChoreDriver>()?.GetCurrentChore()?.choreType.Id; }
                            maxDx = Mathf.Max(maxDx, Mathf.Abs(dock.RemoteWorker.transform.position.x - dock.transform.position.x));
                            dockW = Mathf.Max(dockW, Obj(dk).GetComponent<EnergyConsumer>().WattsUsed);
                            dockActive |= Obj(dk).GetComponent<Operational>().IsActive;
                        }
                        termW = Mathf.Max(termW, Obj("T").GetComponent<EnergyConsumer>().WattsUsed);
                        termActive |= Obj("T").GetComponent<Operational>().IsActive;
                        fabW = Mathf.Max(fabW, c.GetComponent<EnergyConsumer>().WattsUsed);
                        if (term.worker != null) opName = term.worker.name;
                        if (term.CurrentDock != lastDock) { docks += " t=" + K(Now - t0) + "->" + (term.CurrentDock == null ? "none" : term.CurrentDock.GetProperName()); lastDock = term.CurrentDock; }
                    });
                    float out1 = fab.outStorage.MassStored() + Loose(11, 6, 62, 10).Where(x => x.PrefabID() == SimHashes.Sand.CreateTag()).Sum(x => x.PrimaryElement.Mass);
                    o.Append("  ").Append(p[2]).Append(" order done=").Append(ok[0]).Append(" after ").Append(K(Now - t0)).Append(" game s; operator ").Append(opName).Append("; robot ").Append(robotChore).Append(" max dx ").Append(K(maxDx)).Append("; sand +").Append(K(out1 - out0)).Append(" kg\n");
                    o.Append("  max W: dock ").Append(K(dockW)).Append(" (active ").Append(dockActive).Append(") controller ").Append(K(termW)).Append(" (active ").Append(termActive).Append(") crusher ").Append(K(fabW)).Append("; databank ").Append(K(bank0)).Append(" -> ").Append(K(Obj("T").GetComponent<Storage>().MassStored())).Append(" kg\n");
                    o.Append("  operator XP: total ").Append(K(xp0)).Append(" -> ").Append(K(resume.TotalExperienceGained)).Append(", Machinery ").Append(K(ax0)).Append(" -> ").Append(K(levels.GetAttributeLevel("Machinery").experience)).Append(" (share option ").Append(GravitasToolkit.Core.Options.Instance.RemoteWorkExperience).Append("%)\n");
                    if (docks.Length > 0) o.Append("  controller links:").Append(docks).Append('\n');
                    r.Check(ok[0] && worked && opName == op.name, "order done by the Remote Worker with " + op.GetProperName() + " at the controller");
                    break;
                }
                case "follow":
                {
                    var term = Obj("T").GetComponent<RemoteWorkTerminal>();
                    RemoteWorkerDock d1 = Obj("D1").GetComponent<RemoteWorkerDock>(), d2 = Obj("D2").GetComponent<RemoteWorkerDock>();
                    var f1 = Obj("C1").GetComponent<ComplexFabricator>(); var f2 = Obj("C2").GetComponent<ComplexFabricator>();
                    term.FutureDock = d1;
                    Queue(f1, 0);
                    // Operator far from the controller, so that the walk to it can be watched.
                    yield return PutDupe(3, L(9, 6), o);
                    Queue(f2, 1);
                    bool[] ok = new bool[1];
                    float t0 = Now;
                    yield return RunUntil(() => term.CurrentDock == d2, 10f, ok, FeedPipes);
                    r.Check(ok[0], "controller follows the work to the other dock", "after " + K(Now - t0) + " s");
                    // As soon as the job is claimed (operator on the way), give the home dock work: the link must not move.
                    yield return RunUntil(() => d2.terminal == term, 20f, ok, FeedPipes);
                    o.Append("  job claimed after ").Append(K(Now - t0)).Append(" s, operator ").Append(term.worker == null ? "walking" : "at the controller").Append('\n');
                    Queue(f1, 1);
                    bool moved = false;
                    yield return RunUntil(() => d2.terminal == null && term.worker == null, 150f, ok, () => { FeedPipes(); if (term.CurrentDock != d2) moved = true; });
                    r.Check(!moved, "no switch while the job is claimed or worked");
                    yield return RunUntil(() => term.CurrentDock == d1, 10f, ok, FeedPipes);
                    r.Check(ok[0], "returns to the home dock that has work");
                    yield return RunUntil(() => f1.GetRecipeQueueCount(CrushRecipe(f1)) == 0 && d1.terminal == null && term.worker == null, 150f, ok, FeedPipes);
                    o.Append("  home job done=").Append(ok[0]).Append("; ").Append(Term("T")).Append('\n');
                    // "nothing": the player unlinks; work elsewhere must not pull it.
                    term.FutureDock = null;
                    Queue(f2, 1);
                    yield return RunFor(6f);
                    r.Check(term.CurrentDock == null, "a controller set to no dock stays unlinked", Term("T"));
                    Queue(f2, 0);
                    term.FutureDock = d1;
                    yield return Kit.Frames(2);
                    o.Append("  ").Append(Term("T")).Append('\n');
                    break;
                }
                case "autolink":
                {
                    GameObject t2 = Build("RemoteWorkTerminal", L(7, 6), o);
                    Put("T2", t2);
                    yield return RunFor(3f);
                    var term2 = t2.GetComponent<RemoteWorkTerminal>();
                    o.Append("  ").Append(Term("T2")).Append('\n');
                    r.Check(term2.CurrentDock == Obj("D2").GetComponent<RemoteWorkerDock>(), "new controller links itself to the free dock");
                    break;
                }
                case "opt":
                {
                    SetOpt("RemoteWork=false", o);
                    yield return RunFor(2f);
                    var dock = Obj("D1").GetComponent<RemoteWorkerDock>();
                    o.Append("  off: ").Append(Dock("D1")).Append(" status=[").Append(Status(Obj("D1"))).Append("] T status=[").Append(Status(Obj("T"))).Append("]\n");
                    r.Check(!dock.providers.Any(x => (x as Component)?.gameObject == Obj("C1")) && !Status(Obj("D1")).Contains("reach") && !Status(Obj("T")).Contains("Controls")
                        && Obj("D1").GetComponent<RangeVisualizer>().RangeMax.x == 12, "master switch off: back to 12 tiles, status lines gone");
                    SetOpt("RemoteWork=true", o);
                    yield return RunFor(2f);
                    r.Check(dock.providers.Any(x => (x as Component)?.gameObject == Obj("C1")) && Status(Obj("T")).Contains("Controls"), "master switch on: reach and status back");
                    break;
                }
                case "post":
                {
                    o.Append("  ").Append(Dock("D1")).Append("\n  ").Append(Term("T")).Append("\n  ").Append(Term("T2")).Append('\n');
                    var link = Obj("T").GetComponent<RemoteWork.TerminalLink>();
                    r.Check(link.Home == Obj("D1").GetComponent<RemoteWorkerDock>(), "home dock kept after load");
                    r.Check(Obj("D1").GetComponent<RemoteWorkerDock>().providers.Any(x => (x as Component)?.gameObject == Obj("C1")), "crusher at 18 tiles in reach after load");
                    break;
                }
            }
        }

        // ================================================================== blueprints

        private static BatchStyles BsFeature => (BatchStyles)Kit.Feature("BatchStyles");

        private static List<BuildingFacade> OfType(BuildingDef def, int w, bool sites = true)
        {
            var list = new List<BuildingFacade>();
            var lists = SaveLoader.Instance.saveManager.GetLists();
            foreach (Tag t in sites ? new[] { def.Tag, TagManager.Create(def.PrefabID + "UnderConstruction") } : new[] { def.Tag })
                if (lists.TryGetValue(t, out List<SaveLoadRoot> roots))
                    foreach (SaveLoadRoot root in roots)
                        if (root != null && root.gameObject.GetMyWorldId() == w && root.GetComponent<BuildingFacade>() != null && root.GetComponent<Building>()?.Def == def) list.Add(root.GetComponent<BuildingFacade>());
            return list;
        }

        private static string Fac(BuildingFacade f) => string.IsNullOrEmpty(f.CurrentFacade) ? "DEFAULT_FACADE" : f.CurrentFacade;

        private static IEnumerator Bs(string[] p, StringBuilder o, Report r)
        {
            BatchStyles bs = BsFeature;
            switch (p[1])
            {
                case "list":
                {
                    int w = world;
                    var facades = Db.GetBuildingFacades().resources;
                    o.Append("  unlocked facades: ").Append(facades.Count(f => f.IsUnlocked())).Append(" of ").Append(facades.Count).Append('\n');
                    foreach (var g in facades.GroupBy(f => f.PrefabID))
                    {
                        BuildingDef def = Assets.GetBuildingDef(g.Key);
                        if (def == null) continue;
                        var items = OfType(def, w, false);
                        int inRooms = items.Count(b => Game.Instance.roomProber.GetRoomOfGameObject(b.gameObject) != null);
                        var owned = g.Where(f => f.IsUnlocked()).ToList();
                        if (items.Count == 0 && owned.Count == 0) continue;
                        o.Append("  ").Append(g.Key).Append(": ").Append(items.Count).Append(" built (").Append(inRooms).Append(" in rooms), owned ").Append(owned.Count).Append('/').Append(g.Count())
                            .Append(owned.Count > 0 ? " e.g. " + owned[0].Id : "").Append(" current: ").Append(string.Join(",", items.GroupBy(Fac).Select(x => x.Key + "=" + x.Count()))).Append('\n');
                    }
                    break;
                }
                case "sel":
                {
                    BuildingDef def = Assets.GetBuildingDef(p[2]);
                    var items = OfType(def, world, false);
                    GameObject go;
                    if (p.Length > 3 && p[3] == "room") go = items.Select(b => b.gameObject).FirstOrDefault(b => Game.Instance.roomProber.GetRoomOfGameObject(b) != null);
                    else if (p.Length > 3 && p[3] == "noroom") go = items.Select(b => b.gameObject).FirstOrDefault(b => Game.Instance.roomProber.GetRoomOfGameObject(b) == null);
                    else go = items[p.Length > 3 ? int.Parse(p[3]) : 0].gameObject;
                    if (!r.Require(go != null, "a " + p[2] + " to select")) break;
                    Put("BSsel", go);
                    Kit.Deselect();
                    yield return Kit.Frames(2);
                    Kit.Focus(go, 8f);
                    Kit.Select(go);
                    yield return Kit.Frames(6);
                    DetailsScreen.Instance.SelectSideScreenTab(DetailsScreen.SidescreenTabTypes.Blueprints);
                    yield return Kit.Frames(10);
                    Row(o, r);
                    break;
                }
                case "row": Row(o, r); break;
                case "skin":
                {
                    GameObject go = Obj("BSsel");
                    var f = go.GetComponent<BuildingFacade>();
                    if (p[2] == "default") f.ApplyDefaultFacade(false);
                    else f.ApplyBuildingFacade(Db.GetBuildingFacades().Get(p[2]), false);
                    yield return Kit.Frames(2);
                    Panel()?.Refresh();
                    yield return Kit.Frames(2);
                    Row(o, r);
                    break;
                }
                case "click":
                {
                    GameObject go = Obj("BSsel");
                    var f = go.GetComponent<BuildingFacade>();
                    string want = Fac(f);
                    BuildingDef def = go.GetComponent<Building>().Def;
                    bool room = p[2] == "room";
                    Room rm = Game.Instance.roomProber.GetRoomOfGameObject(go);
                    var all = OfType(def, go.GetMyWorldId());
                    var scope = room ? all.Where(b => rm != null && Game.Instance.roomProber.GetCavityForCell(Grid.PosToCell(b)) == rm.cavity).ToList() : all;
                    int otherWorlds = Components.BuildingCompletes.Items.Count(b => b != null && b.Def == def && b.GetMyWorldId() != go.GetMyWorldId());
                    var otherBefore = Components.BuildingCompletes.Items.Where(b => b != null && b.Def == def && b.GetMyWorldId() != go.GetMyWorldId()).Select(b => Fac(b.GetComponent<BuildingFacade>())).ToList();
                    int differ = scope.Count(b => b != f && Fac(b) != want);
                    var row = bs.rows.Values.First();
                    KButton btn = room ? row.room : row.all;
                    o.Append("  clicking ").Append(room ? "room" : "all").Append(" label=\"").Append((room ? row.roomText : row.allText).text).Append("\" interactable=").Append(btn.isInteractable).Append("; ").Append(differ).Append(" differ in scope of ").Append(scope.Count).Append(", ").Append(otherWorlds).Append(" on other worlds\n");
                    float t0 = Time.realtimeSinceStartup;
                    btn.SignalClick(KKeyCode.Mouse0);
                    yield return Kit.Frames(3);
                    ConfirmDialogScreen dlg = UnityEngine.Object.FindObjectsOfType<ConfirmDialogScreen>().FirstOrDefault(x => x.isActiveAndEnabled);
                    if (dlg != null)
                    {
                        o.Append("  confirm dialog: ").Append(string.Join(" || ", Kit.Texts(dlg.gameObject))).Append(" rect ").Append(Rect(dlg)).Append('\n');
                        if (p.Length > 3 && p[3] == "hold") { o.Append("  dialog left open\n"); break; }
                        if (p.Length > 3 && p[3] == "cancel") dlg.OnSelect_CANCEL(); else dlg.OnSelect_OK();
                        t0 = Time.realtimeSinceStartup;
                    }
                    int frames = 0;
                    while (frames < 400 && scope.Any(b => b != null && Fac(b) != want) && !(p.Length > 3 && p[3] == "cancel")) { frames++; yield return null; }
                    yield return Kit.Frames(3);
                    int same = scope.Count(b => b != null && Fac(b) == want);
                    var otherAfter = Components.BuildingCompletes.Items.Where(b => b != null && b.Def == def && b.GetMyWorldId() != go.GetMyWorldId()).Select(b => Fac(b.GetComponent<BuildingFacade>())).ToList();
                    int outside = room ? all.Count(b => !scope.Contains(b) && Fac(b) == want) : 0;
                    o.Append("  after ").Append(frames).Append(" frames (").Append(K(Time.realtimeSinceStartup - t0)).Append(" s real): ").Append(same).Append('/').Append(scope.Count).Append(" use ").Append(want).Append("; other worlds unchanged=").Append(otherBefore.SequenceEqual(otherAfter)).Append('\n');
                    Row(o, r);
                    if (p.Length > 3 && p[3] == "cancel") r.Check(scope.Count(b => Fac(b) != want) == differ, "cancelled: nothing changed");
                    else r.Check(same == scope.Count && otherBefore.SequenceEqual(otherAfter), (room ? "room" : "asteroid") + ": every one restyled, other asteroids untouched");
                    break;
                }
                case "site":
                {
                    GameObject go = Obj("BSsel");
                    BuildingDef def = go.GetComponent<Building>().Def;
                    int cell = Kit.FindPlaceableCell(def.PrefabID, Grid.PosToCell(go), 25);
                    ClusterManager.Instance.SetActiveWorld(go.GetMyWorldId());
                    GameObject site = cell == Grid.InvalidCell ? null : def.TryPlace(null, Grid.CellToPosCBC(cell, def.SceneLayer), Orientation.Neutral, def.DefaultElements().ToArray(), (string)null);
                    if (!r.Require(site != null, "construction site placed")) break;
                    Put("BSsite", site);
                    yield return Kit.Frames(3);
                    o.Append("  site at cell ").Append(cell).Append(" facade ").Append(Fac(site.GetComponent<BuildingFacade>())).Append('\n');
                    Panel()?.Refresh();
                    yield return Kit.Frames(2);
                    Row(o, r);
                    break;
                }
                case "sitecheck":
                {
                    GameObject site = Obj("BSsite"), go = Obj("BSsel");
                    o.Append("  site facade ").Append(Fac(site.GetComponent<BuildingFacade>())).Append(" selected ").Append(Fac(go.GetComponent<BuildingFacade>())).Append('\n');
                    r.Check(Fac(site.GetComponent<BuildingFacade>()) == Fac(go.GetComponent<BuildingFacade>()), "construction site restyled too");
                    Util.KDestroyGameObject(site);
                    break;
                }
                case "locked":
                {
                    GameObject go = Obj("BSsel");
                    BuildingDef def = go.GetComponent<Building>().Def;
                    var locked = Db.GetBuildingFacades().resources.FirstOrDefault(f => f.PrefabID == def.PrefabID && !f.IsUnlocked());
                    if (!r.Require(locked != null, "a blueprint not owned for " + def.PrefabID)) break;
                    string before = Fac(go.GetComponent<BuildingFacade>());
                    var all = OfType(def, go.GetMyWorldId());
                    var snapshot = all.Select(Fac).ToList();
                    go.GetComponent<BuildingFacade>().ApplyBuildingFacade(locked, false);
                    Panel()?.Refresh();
                    yield return Kit.Frames(2);
                    Row(o, r);
                    var row = bs.rows.Values.First();
                    r.Check(!row.all.isInteractable && !row.room.isInteractable && row.allTip.GetMultiString(0).Contains("not unlocked"), "buttons refused for a blueprint not owned");
                    bs.OnClick(Panel(), false);
                    yield return Kit.Frames(5);
                    r.Check(all.Where(b => b.gameObject != go).Select(Fac).SequenceEqual(snapshot.Where((s, i) => all[i].gameObject != go)), "a click anyway changes nothing");
                    if (before == "DEFAULT_FACADE") go.GetComponent<BuildingFacade>().ApplyDefaultFacade(false); else go.GetComponent<BuildingFacade>().ApplyBuildingFacade(Db.GetBuildingFacades().Get(before), false);
                    Panel()?.Refresh();
                    break;
                }
                case "copy":
                {
                    // The game's Copy Blueprint tool, from the same tab: source = selected, target = another of the type whose skin differs.
                    GameObject go = Obj("BSsel");
                    string want = Fac(go.GetComponent<BuildingFacade>());
                    BuildingDef def = go.GetComponent<Building>().Def;
                    BuildingFacade target = OfType(def, go.GetMyWorldId(), false).FirstOrDefault(b => b.gameObject != go && Fac(b) != want);
                    if (target == null)
                    {
                        target = OfType(def, go.GetMyWorldId(), false).First(b => b.gameObject != go);
                        target.ApplyDefaultFacade(false);
                        if (want == "DEFAULT_FACADE") { var other = Db.GetBuildingFacades().resources.First(f => f.PrefabID == def.PrefabID && f.IsUnlocked()); target.ApplyBuildingFacade(other, false); }
                    }
                    CosmeticsPanel panel = Panel();
                    panel.copyButton.SignalClick(KKeyCode.Mouse0);
                    yield return Kit.Frames(3);
                    bool active = PlayerController.Instance.ActiveTool == CopyCosmeticsTool.Instance;
                    CopyCosmeticsTool.Instance.OnDragTool(Grid.PosToCell(target), 0);
                    CopyCosmeticsTool.Instance.OnDragComplete(Vector3.zero, Vector3.zero);
                    yield return Kit.Frames(3);
                    o.Append("  copy tool active=").Append(active).Append(" target now ").Append(Fac(target)).Append('\n');
                    r.Check(active && Fac(target) == want, "the game's Copy Blueprint tool still copies");
                    SelectTool.Instance.Activate();
                    break;
                }
                case "opt":
                {
                    SetOpt("BatchStyles=false", o);
                    Panel()?.Refresh();
                    yield return Kit.Frames(2);
                    bool hidden = bs.rows.Values.All(x => !x.root.activeSelf);
                    SetOpt("BatchStyles=true", o);
                    Panel()?.Refresh();
                    yield return Kit.Frames(2);
                    r.Check(hidden && bs.rows.Values.Any(x => x.root.activeSelf), "option off hides the row, on shows it");
                    break;
                }
                case "record":
                {
                    // Kept for the reload checks (with and without the mod): every building of the selected type on this world and its skin.
                    GameObject go = Obj("BSsel");
                    BuildingDef def = go.GetComponent<Building>().Def;
                    var lines = OfType(def, go.GetMyWorldId(), false).Select(b => def.PrefabID + "," + Grid.PosToCell(b) + "," + Fac(b)).ToList();
                    File.AppendAllLines(Path.Combine(Dir, "b7skins.txt"), lines);
                    o.Append("  recorded ").Append(lines.Count).Append(' ').Append(def.PrefabID).Append('\n');
                    break;
                }
                case "verify":
                {
                    int okN = 0, bad = 0;
                    foreach (string line in File.ReadAllLines(Path.Combine(Dir, "b7skins.txt")))
                    {
                        string[] a = line.Split(',');
                        BuildingDef def = Assets.GetBuildingDef(a[0]);
                        GameObject b = Grid.Objects[int.Parse(a[1]), (int)def.ObjectLayer];
                        string now = b == null || b.GetComponent<BuildingFacade>() == null ? "missing" : Fac(b.GetComponent<BuildingFacade>());
                        if (now == a[2]) okN++; else { bad++; if (bad < 5) o.Append("  differs ").Append(line).Append(" now ").Append(now).Append('\n'); }
                    }
                    r.Check(bad == 0, "skins kept after load", okN + " same, " + bad + " differ");
                    break;
                }
            }
        }

        private static CosmeticsPanel Panel() => BsFeature.rows.Keys.FirstOrDefault(k => k != null);

        private static void Row(StringBuilder o, Report r)
        {
            BatchStyles bs = BsFeature;
            CosmeticsPanel panel = Panel();
            if (panel == null || bs.rows.Count == 0) { o.Append("  no row made\n"); r.Check(false, "row exists"); return; }
            var row = bs.rows[panel];
            GameObject go = panel.selectedTarget;
            o.Append("  target ").Append(go?.PrefabID().Name).Append(" facade ").Append(go == null ? "-" : Fac(go.GetComponent<BuildingFacade>())).Append(" room=").Append(go == null ? "-" : Game.Instance.roomProber.GetRoomOfGameObject(go)?.roomType.Id ?? "none").Append('\n');
            o.Append("  row active=").Append(row.root.activeInHierarchy).Append(" rect ").Append(Rect(row.root.transform)).Append(" copyButton rect ").Append(Rect(panel.copyButton)).Append(" panel rect ").Append(Rect(panel)).Append('\n');
            o.Append("  [").Append(row.allText.text).Append("] interactable=").Append(row.all.isInteractable).Append(" tip=\"").Append(row.allTip.GetMultiString(0).Replace("\n", " / ")).Append("\"\n");
            o.Append("  [").Append(row.roomText.text).Append("] interactable=").Append(row.room.isInteractable).Append(" tip=\"").Append(row.roomTip.GetMultiString(0).Replace("\n", " / ")).Append("\"\n");
        }

        // ================================================================== rocket interior

        private static IEnumerator Rk(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "list":
                    foreach (WorldContainer wc in ClusterManager.Instance.WorldContainers.Where(w => w.IsModuleInterior))
                    {
                        Clustercraft craft = wc.GetComponent<Clustercraft>();
                        o.Append("  interior world ").Append(wc.id).Append(" '").Append(wc.GetProperName()).Append("' craft status ").Append(craft?.Status).Append(" dupes ").Append(Kit.Dupes().Count(m => m.GetMyWorldId() == wc.id)).Append('\n');
                    }
                    break;
                case "make":
                {
                    WorldContainer start = ClusterManager.Instance.GetWorld(world);
                    bool ib = DebugHandler.InstantBuildMode;
                    DebugHandler.InstantBuildMode = true;
                    LaunchPad pad = null;
                    for (int i = 0; i < 40 && pad == null; i++)
                    {
                        int c = ClusterManager.Instance.GetRandomSurfaceCell(start.id, 9);
                        if (c < 0) continue;
                        Vector2I xy = Grid.CellToXY(c);
                        GameObject padGo = Kit.SpawnBuilding("LaunchPad", Grid.XYToCell(xy.x - 4, xy.y), out string fail);
                        if (padGo != null) pad = padGo.GetComponent<LaunchPad>();
                    }
                    if (!r.Require(pad != null, "launch pad built")) { DebugHandler.InstantBuildMode = ib; break; }
                    yield return Kit.Frames(5);
                    BuildingDef engineDef = Assets.GetBuildingDef("CO2Engine");
                    BuildingDef habitatDef = Assets.GetBuildingDef("HabitatModuleSmall");
                    GameObject engine = pad.AddBaseModule(engineDef, engineDef.DefaultElements().ToArray());
                    yield return Kit.Frames(5);
                    GameObject habitat = engine.GetComponent<ReorderableBuilding>().AddModule(habitatDef, habitatDef.DefaultElements().ToArray());
                    yield return Kit.Frames(30);
                    DebugHandler.InstantBuildMode = ib;
                    Clustercraft craft = engine.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>();
                    WorldContainer interior = craft.ModuleInterface.GetInteriorWorld();
                    o.Append("  rocket built, interior world ").Append(interior?.id.ToString() ?? "none").Append('\n');
                    r.Check(interior != null, "habitat interior exists");
                    break;
                }
                case "check":
                {
                    int w = int.Parse(p[2]);
                    WorldContainer wc = ClusterManager.Instance.GetWorld(w);
                    ClusterManager.Instance.SetActiveWorld(w);
                    yield return Kit.Frames(5);
                    foreach (string id in new[] { SmallElectrobankDischargerConfig.ID, LargeElectrobankDischargerConfig.ID, ElectrobankChargerConfig.ID, "FloorLamp", "LaunchPad" })
                    {
                        BuildingDef def = Assets.GetBuildingDef(id);
                        var state = PlanScreen.Instance.GetBuildableStateForDef(def);
                        int cell = FirstPlaceable(def, wc);
                        string why = "";
                        if (cell == Grid.InvalidCell)
                        {
                            for (int y = (int)wc.minimumBounds.y; y <= (int)wc.maximumBounds.y && why.Length == 0; y++)
                                for (int x = (int)wc.minimumBounds.x; x <= (int)wc.maximumBounds.x; x++)
                                {
                                    int c = Grid.XYToCell(x, y);
                                    if (Grid.IsValidCell(c) && !Grid.Solid[c] && Grid.Solid[Grid.CellBelow(c)] && !def.IsValidPlaceLocation(null, c, Orientation.Neutral, out why)) break;
                                }
                        }
                        KPrefabID kp = def.BuildingComplete.GetComponent<KPrefabID>();
                        o.Append("  ").Append(id).Append(": build menu state ").Append(state).Append(", placeable cell ").Append(cell == Grid.InvalidCell ? "none (" + why + ")" : cell.ToString())
                            .Append(" tags RocketInteriorBuilding=").Append(kp.HasTag(GameTags.RocketInteriorBuilding)).Append(" NotRocketInteriorBuilding=").Append(kp.HasTag(GameTags.NotRocketInteriorBuilding)).Append('\n');
                    }
                    break;
                }
                case "build":
                {
                    int w = int.Parse(p[2]);
                    WorldContainer wc = ClusterManager.Instance.GetWorld(w);
                    ClusterManager.Instance.SetActiveWorld(w);
                    BuildingDef dis = Assets.GetBuildingDef(SmallElectrobankDischargerConfig.ID), lamp = Assets.GetBuildingDef("FloorLamp");
                    int dc = FirstPlaceable(dis, wc);
                    if (!r.Require(dc != Grid.InvalidCell, "discharger placeable inside")) break;
                    GameObject d = dis.Build(dc, Orientation.Neutral, null, dis.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: Now);
                    Put("RKdis", d);
                    yield return Kit.Frames(3);
                    int lc = Grid.InvalidCell;
                    for (int dx = 2; dx < 8 && lc == Grid.InvalidCell; dx++)
                        foreach (int c in new[] { Grid.OffsetCell(dc, dx, 0), Grid.OffsetCell(dc, -dx, 0) })
                            if (Grid.IsValidCell(c) && Grid.WorldIdx[c] == w && lamp.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) && lamp.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _)) { lc = c; break; }
                    if (!r.Require(lc != Grid.InvalidCell, "lamp placeable beside it")) break;
                    GameObject l = lamp.Build(lc, Orientation.Neutral, null, lamp.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: Now);
                    Put("RKlamp", l);
                    yield return Kit.Frames(3);
                    Kit.Focus(d, 8f);
                    yield return Kit.Frames(5);
                    yield return DragAt("Wire", new List<int>(PathCells(d.GetComponent<Building>().GetPowerOutputCell(), l.GetComponent<Building>().GetPowerInputCell())));
                    int filled = 0;
                    for (int y = (int)wc.minimumBounds.y; y <= (int)wc.maximumBounds.y; y++)
                        for (int x = (int)wc.minimumBounds.x; x <= (int)wc.maximumBounds.x; x++)
                        {
                            int gc = Grid.XYToCell(x, y);
                            if (Grid.IsValidCell(gc) && Grid.WorldIdx[gc] == w && !Grid.Solid[gc] && Grid.Element[gc].id == SimHashes.Vacuum) { SimMessages.ReplaceElement(gc, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.5f, 293f); filled++; }
                        }
                    o.Append("  interior vacuum cells filled with oxygen: ").Append(filled).Append('\n');
                    MinionIdentity m = Dupe(0);
                    int prev = m.GetMyWorldId();
                    m.GetComponent<ChoreDriver>().StopChore(); m.GetComponent<Navigator>().Stop();
                    m.transform.SetPosition(Grid.CellToPos(lc, CellAlignment.Bottom, Grid.SceneLayer.Move));
                    ClusterManager.Instance.MigrateMinion(m, w, prev);
                    m.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
                    FillDupe(m);
                    Spawn(ElectrobankConfig.ID, lc);
                    o.Append("  discharger at ").Append(dc).Append(", lamp at ").Append(lc).Append(", ").Append(m.GetProperName()).Append(" moved inside; ").Append(Flags(d)).Append('\n');
                    bool[] ok = new bool[1];
                    Storage st = d.GetComponent<Storage>();
                    yield return RunUntil(() => st.items.Count > 0 && l.GetComponent<Operational>().IsActive, 120f, ok);
                    yield return RunFor(3f);
                    o.Append("  discharger stored ").Append(Items(st)).Append(" ").Append(Flags(d)).Append("; lamp ").Append(Flags(l)).Append(" powered=").Append(l.GetComponent<EnergyConsumer>().IsPowered).Append('\n');
                    r.Check(ok[0], "a Duplicant inside delivered a bank and the lamp runs on it");
                    break;
                }
            }
        }

        private static IEnumerable<int> PathCells(int a, int b)
        {
            Grid.CellToXY(a, out int x0, out int y0); Grid.CellToXY(b, out int x1, out int y1);
            int x = x0, y = y0;
            yield return a;
            while (x != x1) { x += Math.Sign(x1 - x); yield return Grid.XYToCell(x, y); }
            while (y != y1) { y += Math.Sign(y1 - y); yield return Grid.XYToCell(x, y); }
        }

        private static int FirstPlaceable(BuildingDef def, WorldContainer wc)
        {
            for (int y = (int)wc.minimumBounds.y; y <= (int)wc.maximumBounds.y; y++)
                for (int x = (int)wc.minimumBounds.x; x <= (int)wc.maximumBounds.x; x++)
                {
                    int c = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(c) && Grid.WorldIdx[c] == wc.id && def.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) && def.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _)) return c;
                }
            return Grid.InvalidCell;
        }

        // ================================================================== EfficientSupply leftovers

        private static FilteredStorage FS(GameObject go)
        {
            StorageLocker sl = go.GetComponent<StorageLocker>();
            if (sl != null) return sl.filteredStorage;
            return go.GetComponent<SolidConduitInbox>().filteredStorage;
        }

        private static IEnumerator Es(string[] p, StringBuilder o, Report r)
        {
            var sand = new HashSet<Tag> { SimHashes.SandStone.CreateTag() };
            DiscoveredResources.Instance.Discover(SimHashes.SandStone.CreateTag(), GameTags.BuildableRaw);
            switch (p[1])
            {
                case "loader":
                {
                    float secs = F(p[2]);
                    SetOpt("EfficientSupplyBinTopUp=" + p[3], o);
                    SetOpt("EfficientSupply=" + (p[4] == "on" ? "true" : "false"), o);
                    GameObject inbox = Obj("LD");
                    if (inbox == null)
                    {
                        inbox = Build("SolidConduitInbox", L(44, 1), o); Put("LD", inbox);
                        GameObject outbox = Build("SolidConduitOutbox", L(48, 1), o); Put("RC", outbox);
                        Put("GL", Build("DevGenerator", L(44, 4), o));
                        yield return Kit.Frames(3);
                        yield return DragAt("SolidConduit", Line(44, 1, 48, 1));
                        yield return DragAt("Wire", Path2(L(44, 4), inbox.GetComponent<Building>().GetPowerInputCell()));
                        yield return Kit.Frames(5);
                        inbox.GetComponent<TreeFilterable>().UpdateFilters(sand);
                    }
                    if (Grid.Objects[L(46, 1), (int)ObjectLayer.SolidConduit] == null) yield return DragAt("SolidConduit", Line(44, 1, 48, 1));
                    if (Grid.Objects[L(44, 3), (int)ObjectLayer.Wire] == null) yield return DragAt("Wire", Path2(L(44, 4), inbox.GetComponent<Building>().GetPowerInputCell()));
                    Storage st = inbox.GetComponent<Storage>();
                    Storage rc = Obj("RC").GetComponent<Storage>();
                    foreach (GameObject it in st.items.ToList()) { st.Remove(it); Util.KDestroyGameObject(it); }
                    foreach (Pickupable pk in Loose(42, 1, 62, 4)) Util.KDestroyGameObject(pk.gameObject);
                    yield return Kit.Frames(2);
                    st.Store(SpawnKg(SimHashes.SandStone, L(44, 1), 1000f), true);
                    FS(inbox).FilterChanged();
                    for (int i = 0; i < 4; i++) SpawnKg(SimHashes.SandStone, L(52 + i * 3, 1), 400f);
                    yield return PutDupe(2, L(60, 1), o);
                    o.Append("  loader ").Append(Flags(inbox)).Append(" status=[").Append(Status(inbox)).Append("] rail=").Append(Grid.Objects[L(46, 1), (int)ObjectLayer.SolidConduit] != null).Append('\n');
                    SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
                    float t0 = Now, min = float.MaxValue, drained = 0f, deadline = Time.realtimeSinceStartup + 280f, tMin = 0f;
                    bool hadReq = FS(inbox).fetchList != null;
                    int trips = 0; float delivered = 0f;
                    Chore last = null;
                    ChoreDriver drv = Dupe(2).GetComponent<ChoreDriver>();
                    var events = new StringBuilder();
                    while (Now - t0 < secs && Time.realtimeSinceStartup < deadline)
                    {
                        foreach (GameObject it in rc.items.ToList()) { drained += it.GetComponent<PrimaryElement>().Mass; rc.Remove(it); Util.KDestroyGameObject(it); }
                        float m = st.MassStored();
                        if (m < min) { min = m; tMin = Now - t0; }
                        bool req = FS(inbox).fetchList != null;
                        if (req != hadReq) { events.Append(" t=").Append(K(Now - t0)).Append(req ? " ask@" : " closed@").Append(K(m)); hadReq = req; }
                        Chore c = drv.GetCurrentChore();
                        if (c != last && c is FetchAreaChore fac) { trips++; float a = fac.smi.deliveries.Sum(x => x.amount); delivered += a; events.Append(" t=").Append(K(Now - t0)).Append(" trip ").Append(K(a)); }
                        last = c;
                        yield return null;
                    }
                    Kit.Pause();
                    o.Append("  events:").Append(events).Append('\n');
                    o.Append("  SUMMARY topup=").Append(p[3]).Append(" ES=").Append(p[4]).Append(": ").Append(K(Now - t0)).Append(" game s, drained ").Append(K(drained)).Append(" kg through the rail, ").Append(trips).Append(" trips (").Append(K(delivered)).Append(" kg), min stored ").Append(K(min)).Append(" at t=").Append(K(tMin)).Append(", end ").Append(K(st.MassStored())).Append('\n');
                    r.Check(drained > 100f, "the rail drains the loader", K(drained));
                    r.Check(min > 0f, "loader never ran dry (topup " + p[3] + ", ES " + p[4] + ")", "min " + K(min));
                    break;
                }
                case "sweep":
                {
                    SetOpt("EfficientSupply=" + (p[2] == "on" ? "true" : "false"), o);
                    GameObject arm = Obj("ARM");
                    if (arm == null)
                    {
                        arm = Build("SolidTransferArm", L(56, 4), o); Put("ARM", arm);
                        GameObject bin = Build("StorageLocker", L(60, 1), o); Put("BIN", bin);
                        Put("GS", Build("DevGenerator", L(59, 4), o));
                        yield return Kit.Frames(3);
                        yield return DragAt("Wire", Path2(L(59, 4), arm.GetComponent<Building>().GetPowerInputCell()));
                        bin.GetComponent<TreeFilterable>().UpdateFilters(sand);
                        bin.GetComponent<StorageLocker>().UserMaxCapacity = 2000f;
                        FS(bin).FilterChanged();
                    }
                    // The ES-bay Duplicant goes to the robot bay so that only the sweeper carries.
                    yield return PutDupe(2, L(2, 1), o);
                    Storage bst = Obj("BIN").GetComponent<Storage>();
                    foreach (GameObject it in bst.items.ToList()) { bst.Remove(it); Util.KDestroyGameObject(it); }
                    if (Obj("LD") != null) Obj("LD").GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                    foreach (Pickupable pk in Loose(49, 1, 62, 4)) Util.KDestroyGameObject(pk.gameObject);
                    yield return Kit.Frames(2);
                    foreach (int x in new[] { 52, 54, 55, 57, 58 }) SpawnKg(SimHashes.SandStone, L(x, 1), 20f);
                    yield return Kit.Frames(2);
                    o.Append("  arm ").Append(Flags(arm)).Append(" loose: ").Append(string.Join(", ", Loose(49, 1, 62, 4).Select(Item))).Append('\n');
                    ChoreDriver drv = arm.GetComponent<ChoreDriver>();
                    Chore last = null;
                    var trips = new List<string>();
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => !Loose(49, 1, 62, 4).Any(x => x.PrefabID() == SimHashes.SandStone.CreateTag()), 90f, ok, () =>
                    {
                        Chore c = drv.GetCurrentChore();
                        if (c != last && c is FetchAreaChore fac)
                            trips.Add("stacks=" + fac.smi.fetchables.Count + " deliver=" + K(fac.smi.deliveries.Sum(x => x.amount)));
                        last = c;
                    });
                    o.Append("  SUMMARY sweeper ES=").Append(p[2]).Append(": ").Append(trips.Count).Append(" trips [").Append(string.Join("; ", trips)).Append("] bin=").Append(K(bst.MassStored())).Append(" done=").Append(ok[0]).Append('\n');
                    break;
                }
            }
        }

        // ================================================================== MoreRooms legend, smoke

        private static void Legend(StringBuilder o)
        {
            List<RoomType> list = new List<RoomType>(Db.Get().RoomTypes.resources);
            list.Sort((a, b) => a.sortKey.CompareTo(b.sortKey));
            o.Append("  sorted by key: ").Append(string.Join(", ", list.Select(t => t.sortKey + ":" + t.Id))).Append('\n');
            List<LegendEntry> legend = new OverlayModes.Rooms().GetCustomLegendData();
            o.Append("  legend as built: ").Append(string.Join(", ", legend.Take(6).Select(e => ToolkitProbe.Ui.StripTags(e.name.Split('\n')[0])))).Append('\n');
        }

        private static IEnumerator Smoke(float realSecs, StringBuilder o, Report r)
        {
            // Speed 3 with the boosted Rover digging: the perk check runs from the chore system's threads.
            GameObject rover = Obj("R1");
            int marked = 0;
            for (int x = 36; x <= 40; x++)
                for (int y = 1; y <= 4; y++)
                    if (Grid.Solid[L(x, y)] && Grid.Objects[L(x, y), (int)ObjectLayer.DigPlacer] == null && DigTool.PlaceDig(L(x, y)) != null) marked++;
            Refill(o);
            SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
            float g0 = Now, t0 = Time.realtimeSinceStartup;
            int frames = 0;
            while (Time.realtimeSinceStartup - t0 < realSecs) { frames++; FeedPipes(); yield return null; }
            Kit.Pause();
            int left = 0;
            for (int x = 36; x <= 40; x++) for (int y = 1; y <= 4; y++) if (Grid.Solid[L(x, y)]) left++;
            o.Append("  ").Append(K(realSecs)).Append(" s real = ").Append(K(Now - g0)).Append(" game s, ").Append(frames).Append(" frames; marked ").Append(marked).Append(", solid left ").Append(left).Append("\n  ").Append(Robot("R1")).Append('\n');
        }
    }
}
