// Batch 14 (2026-11-19): Remote Worker ladder climbing, root cause and fix check. arg: ';'-separated steps.
// Lab "rc" 32x19 (lab-relative x,y): L0 y1..4, L1 y6..7, L2 y9..12 (dock floor), L3 y14..17, floors y0/5/8/13, roof y18,
// shaft x12 with holes (12,5) (12,8) (12,13) and a ladder x12 y1..14. T controller (4,9), D1 dock (9,9), C1 crusher L3 (26,14)
// one floor up, C2 crusher L0 (26,1) two floors down, planter PB (10,9); wall x7 seals the operator room x1..6 on L2. Origin in %TEMP%\ToolkitProbe\b14lab.txt, objects in
// b14obj.txt (delete it before a new launch), operator in b14dupes.txt.
// Steps:
//   find | carve | climbon (test-only: climbing grid without the mod's switch) | build | dupe | status | refill | run:<s>
//   trace:<C1|C2>:<s> (per-frame robot trace into b14trace.txt, Harmony prefixes in this file only) | nofall (test-only: robot
//   without its Pickupable faller) | job:<C1|C2>[:<max s>] | mid:<C1|C2> (run until mid-ladder, pause, camera) | save:<name>
//   after (robot state after a load) | decon:<dy> (remove the ladder cell at robot cell + dy) | watch:<s> | reach | show
//   farm (planter harvest, 2a) | grid (which grid / faller / watchdog the robot has)
// Entry point: ToolkitTests.B14Test.Load <name> (in-session load of a ToolkitTest save; pause first).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class B14Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static string LabFile => Path.Combine(Dir, "b14lab.txt");
        private static string ObjFile => Path.Combine(Dir, "b14obj.txt");
        private static string DupeFile => Path.Combine(Dir, "b14dupes.txt");
        private static string TraceFile => Path.Combine(Dir, "b14trace.txt");
        private static string SaveDir => Kit.SaveDir;

        private const int W = 32, H = 19, ShaftX = 12;
        private static readonly int[][] Interiors =
        {
            new[] { 1, 1, 30, 4 }, new[] { 1, 6, 30, 7 }, new[] { 1, 9, 6, 12 }, new[] { 8, 9, 30, 12 }, new[] { 1, 14, 30, 17 },
            new[] { 12, 5, 12, 5 }, new[] { 12, 8, 12, 8 }, new[] { 12, 13, 12, 13 },
        };
        private static int labX, labY, labWorld = -1;

        public static string Load(string arg)
        {
            string path = SaveDir + arg + ".sav";
            if (!File.Exists(path)) return "ERR no " + path + "\nRESULT FAIL";
            if (!Kit.Paused) return "ERR pause first\nRESULT FAIL";
            LoadScreen.DoLoad(path);
            return "loading " + path + "\nRESULT PASS 1/1";
        }

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B14 " + arg, o);
            LoadLab();
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                if (p[0] != "find" && p[0] != "climbon" && p[0] != "run" && p[0] != "save" && labX == 0)
                {
                    r.Check(false, "lab found (find)");
                    break;
                }
                switch (p[0])
                {
                    case "find": e = FindLab(o, r); break;
                    case "carve": e = Carve(o, r); break;
                    case "climbon": ClimbOn(o, r); break;
                    case "build": e = BuildLab(o, r); break;
                    case "dupe": e = PickDupe(o, r); break;
                    case "status": Status(o, r); break;
                    case "refill": Refill(); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                    case "trace": e = Trace(p[1], F(p[2]), o, r); break;
                    case "nofall": NoFall(o); break;
                    case "job": e = Job(p[1], p.Length > 2 ? F(p[2]) : 200f, o, r); break;
                    case "mid": e = Mid(p[1], o, r); break;
                    case "work": e = Work(p[1], o, r); break;
                    case "after": After(o, r); break;
                    case "decon": e = Decon(p[1], o, r); break;
                    case "watch": e = Watch(F(p[1]), o, r, null); break;
                    case "reach": Reach(o, r); break;
                    case "show": e = Show(o); break;
                    case "farm": e = Farm(o, r); break;
                    case "seal": for (int y = 9; y <= 12; y++) SimMessages.ReplaceAndDisplaceElement(Q(7, y), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f); e = RunFor(1f); break;
                    case "grid": o.Append("  ").Append(RobotLine()).Append('\n'); break;
                    case "banks":
                    {
                        Storage st = Obj("T").GetComponent<Storage>();
                        GameObject bank = Spawn(DatabankHelper.ID, Grid.PosToCell(Obj("T")));
                        bank.GetComponent<PrimaryElement>().Units = 10f;
                        st.Store(bank, true);
                        e = RunFor(2f);
                        o.Append("  terminal ").Append(Flags(Obj("T"))).Append(" databanks ").Append(st.GetAmountAvailable(DatabankHelper.TAG)).Append('\n');
                        break;
                    }
                    default: o.Append("  unknown step\n"); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        // ================================================================== state

        private static void LoadLab()
        {
            if (!File.Exists(LabFile)) return;
            string[] t = File.ReadAllText(LabFile).Trim().Split(',');
            labX = int.Parse(t[0]); labY = int.Parse(t[1]); labWorld = int.Parse(t[2]);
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

        private static MinionIdentity Op()
        {
            if (!File.Exists(DupeFile)) return null;
            string name = File.ReadAllText(DupeFile).Trim();
            return Kit.Dupes().FirstOrDefault(m => m.GetProperName() == name);
        }

        private static int Q(int x, int y) => Grid.XYToCell(labX + x, labY + y);
        private static string XY(int cell) { if (!Grid.IsValidCell(cell)) return "-"; Grid.CellToXY(cell, out int x, out int y); return (x - labX) + "," + (y - labY); }
        private static string XY(GameObject go) => go == null ? "-" : XY(Grid.PosToCell(go));
        private static float F(string s) => float.Parse(s, Inv);
        private static string K(float v) => v.ToString("0.###", Inv);
        private static float Now => GameClock.Instance.GetTime();
        private static RemoteWorkerDock Dock => Obj("D1")?.GetComponent<RemoteWorkerDock>();
        private static RemoteWorkTerminal Term => Obj("T")?.GetComponent<RemoteWorkTerminal>();
        private static RemoteWorkerSM Robot => Dock?.RemoteWorker;

        private static bool InLab(int cell)
        {
            if (!Grid.IsValidCell(cell)) return false;
            Grid.CellToXY(cell, out int x, out int y);
            return Grid.WorldIdx[cell] == labWorld && x >= labX && x < labX + W && y >= labY && y < labY + H;
        }

        // ================================================================== helpers (from B9Test)

        private static IEnumerator RunFor(float gameSec, int speed = 2)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
            Kit.Unpause();
            yield return Kit.GameSeconds(gameSec, 280f);
            Kit.Pause();
        }

        private static IEnumerator RunUntil(Func<bool> cond, float maxGame, bool[] ok, System.Action each = null, int speed = 2)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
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

        private static GameObject Build(string id, int cell, StringBuilder o)
        {
            BuildingDef def = Assets.GetBuildingDef(id);
            if (!def.IsValidPlaceLocation(null, cell, Orientation.Neutral, out string why) && o != null)
                o.Append("  (placement check for ").Append(id).Append(" at ").Append(XY(cell)).Append(": ").Append(why).Append(")\n");
            Tag[] mats = def.DefaultElements().ToArray();
            if (mats.Length > 0 && mats[0] == SimHashes.SolidViscoGel.CreateTag()) mats[0] = SimHashes.Polypropylene.CreateTag();
            GameObject go = def.Build(cell, Orientation.Neutral, null, mats, 293.15f, playsound: false, timeBuilt: Now);
            if (o != null) o.Append("  built ").Append(id).Append(go == null ? " FAILED" : " at " + XY(cell)).Append('\n');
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

        private static void PutStore(Storage st, SimHashes el, float kg) =>
            st.Store(ElementLoader.FindElementByHash(el).substance.SpawnResource(st.transform.position, kg, 293f, byte.MaxValue, 0, prevent_merge: true), true);

        private static GameObject At(int cell, int layer = 1) => Grid.Objects[cell, layer];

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
            int a = from.GetComponent<Building>().GetPowerOutputCell();
            int b = to.GetComponent<Building>().GetPowerInputCell();
            yield return DragAt("Wire", CellPath(a, b));
        }

        private static string Flags(GameObject go)
        {
            Operational op = go == null ? null : go.GetComponent<Operational>();
            if (op == null) return "no Operational";
            return "operational=" + op.IsOperational + (op.IsOperational ? "" : " missing=[" + string.Join(",", op.Flags.Where(kv => !kv.Value).Select(kv => kv.Key.Name)) + "]");
        }

        private static void FillDupe(MinionIdentity m)
        {
            if (m == null) return;
            var a = Db.Get().Amounts;
            a.Calories.Lookup(m)?.SetValue(a.Calories.Lookup(m).GetMax());
            a.Stamina.Lookup(m)?.SetValue(a.Stamina.Lookup(m).GetMax());
            a.Bladder.Lookup(m)?.SetValue(0f);
            a.Stress.Lookup(m)?.SetValue(0f);
        }

        private static void Refill()
        {
            for (int y = 9; y <= 12; y++)
                for (int x = 1; x <= 6; x++)
                {
                    int c = Q(x, y);
                    if (!Grid.Solid[c] && (Grid.Element[c].id != SimHashes.Oxygen || Grid.Mass[c] < 1f)) SimMessages.ReplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.5f, 293f);
                }
            FillDupe(Op());
        }

        private static ComplexRecipe CrushRecipe(ComplexFabricator fab) =>
            fab.GetRecipes().First(rc => rc.ingredients.Length == 1 && rc.ingredients[0].material == SimHashes.SandStone.CreateTag());

        private static void Queue(ComplexFabricator fab, int n)
        {
            ComplexRecipe rc = CrushRecipe(fab);
            fab.SetRecipeQueueCount(rc, n);
            float need = rc.ingredients[0].amount * Math.Max(n, 1) - fab.inStorage.GetAmountAvailable(SimHashes.SandStone.CreateTag());
            if (need > 0f) fab.inStorage.Store(SpawnKg(SimHashes.SandStone, Grid.PosToCell(fab), need), true);
        }

        private static string RobotLine()
        {
            RemoteWorkerSM rob = Robot;
            if (rob == null) return "robot: none";
            Navigator nav = rob.GetComponent<Navigator>();
            GameObject go = rob.gameObject;
            Pickupable pk = rob.GetComponent<Pickupable>();
            bool watchdog = nav.transitionDriver.overrideLayers.Any(l => l.GetType().Name == "ClimbWatchdog");
            return "robot @" + XY(go) + " y=" + K(go.transform.position.y) + " grid=" + nav.NavGridName + " nav=" + nav.CurrentNavType + " moving=" + nav.IsMoving()
                + " state=" + rob.smi.GetCurrentState()?.name + " docked=" + rob.Docked + " ctl=" + rob.ActivelyControlled
                + " faller=" + GameComps.Fallers.Has(go) + " gravity=" + GameComps.Gravities.Has(go) + " handleFaller=" + (pk != null && pk.handleFallerComponents)
                + " watchdog=" + watchdog + " probeY=" + nav.maxProbeRadiusY + " boxNavState=" + RemoteWork.boxNavState + " BoxReach=" + RemoteWork.BoxReach;
        }

        // ================================================================== lab

        private static IEnumerator FindLab(StringBuilder o, Report r)
        {
            labX = labY = 0; labWorld = -1;
            var std = Kit.Dupes().Where(m => Db.Get().Amounts.Calories.Lookup(m) != null && !m.HasTag(GameTags.Minions.Models.Bionic)).ToList();
            int home = std.GroupBy(m => m.GetMyWorldId()).OrderByDescending(g => g.Count()).First().Key;
            var worlds = new List<int> { home };
            worlds.AddRange(ClusterManager.Instance.WorldContainers.Where(x => x != null && x.id != home && x.IsDiscovered && !x.IsModuleInterior).OrderByDescending(x => x.Width * x.Height).Select(x => x.id));
            Vector2I c0 = Grid.PosToXY(std.Where(m => m.GetMyWorldId() == home).OrderBy(m => m.GetProperName()).First().transform.position);
            foreach (int w in worlds)
            {
                WorldContainer wc = ClusterManager.Instance.GetWorld(w);
                Vector2I c = w == home ? c0 : new Vector2I((int)((wc.minimumBounds.x + wc.maximumBounds.x) / 2), (int)((wc.minimumBounds.y + wc.maximumBounds.y) / 2));
                int minX = (int)wc.minimumBounds.x + 3, minY = (int)wc.minimumBounds.y + 3, maxX = (int)wc.maximumBounds.x - 3 - W, maxY = (int)wc.maximumBounds.y - 3 - H;
                var list = new List<Vector2I>();
                for (int y = minY; y <= maxY; y += 3)
                    for (int x = minX; x <= maxX; x += 3)
                        list.Add(new Vector2I(x, y));
                list.Sort((a, b) => (Math.Abs(a.x + W / 2 - c.x) + Math.Abs(a.y + H / 2 - c.y)).CompareTo(Math.Abs(b.x + W / 2 - c.x) + Math.Abs(b.y + H / 2 - c.y)));
                foreach (Vector2I v in list)
                {
                    if (!Fits(v.x, v.y, w)) continue;
                    for (int y = v.y - 3; y < v.y + H + 3; y++)
                        for (int x = v.x - 3; x < v.x + W + 3; x++)
                            if (Grid.IsValidCell(Grid.XYToCell(x, y))) Grid.Reveal(Grid.XYToCell(x, y));
                    yield return Kit.Frames(3);
                    if (!Fits(v.x, v.y, w)) continue;
                    labX = v.x; labY = v.y; labWorld = w;
                    File.WriteAllText(LabFile, labX + "," + labY + "," + labWorld);
                    o.Append("  lab origin ").Append(labX).Append(',').Append(labY).Append(" world ").Append(w).Append(' ').Append(wc.GetProperName()).Append('\n');
                    r.Check(true, "lab place found");
                    yield break;
                }
            }
            r.Check(false, "lab place found");
        }

        private static bool Fits(int x0, int y0, int w)
        {
            for (int y = y0 - 3; y < y0 + H + 3; y++)
                for (int x = x0 - 3; x < x0 + W + 3; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell)) return false;
                    if (Grid.Temperature[cell] > 318f || (Grid.Temperature[cell] < 253f && Grid.Mass[cell] > 0.5f)) return false;
                    if (Grid.Element[cell].IsLiquid && Grid.Mass[cell] > 50f) return false;
                }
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
                    SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            foreach (int[] a in Interiors)
                for (int y = a[1]; y <= a[3]; y++)
                    for (int x = a[0]; x <= a[2]; x++)
                        SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
            for (int y = -3; y < H + 3; y++)
                for (int x = -3; x < W + 3; x++)
                    if (Grid.IsValidCell(Q(x, y))) Grid.Reveal(Q(x, y));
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
                        if (Grid.Objects[Q(x, y), (int)ObjectLayer.Backwall] == null)
                            wall.Build(Q(x, y), Orientation.Neutral, null, wallMats, 293.15f, playsound: false, timeBuilt: Now);
                        if (!Grid.Solid[Q(x, y)])
                            SimMessages.ReplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.5f, 293f);
                    }
            yield return RunFor(1f);
            o.Append("  deleted ").Append(deleted).Append(" loose objects; air at (2,9) ").Append(Grid.Element[Q(2, 9)].id).Append(' ').Append(K(Grid.Mass[Q(2, 9)])).Append(" kg\n");
            r.Check(Grid.Solid[Q(0, 0)] && !Grid.Solid[Q(2, 9)] && !Grid.Solid[Q(ShaftX, 8)] && Grid.Solid[Q(11, 8)], "lab carved (walls, rooms, shaft holes)");
            CameraController.Instance.SnapTo(new Vector3(labX + W / 2, labY + H / 2, CameraController.Instance.transform.position.z), 16f);
        }

        /// <summary>Test-only: the climbing grid exactly as the mod plans it (state 2), without the mod's ClimbingEnabled switch.</summary>
        private static void ClimbOn(StringBuilder o, Report r)
        {
            NavGrid grid = RemoteWork.FindNavGrid("RobotNavGrid");
            KAnimFile[] files = Assets.GetPrefab(RemoteWorkerConfig.ID).GetComponent<KBatchedAnimController>().AnimFiles;
            var kept = new List<NavGrid.Transition>();
            foreach (NavGrid.Transition original in grid.transitions)
            {
                bool walk(NavType t) => t == NavType.Floor || t == NavType.Ladder;
                if (!walk(original.start) || !walk(original.end)) continue;
                NavGrid.Transition t2 = original;
                if (!string.IsNullOrEmpty(t2.preAnim) && !RemoteWork.HasAnim(files, t2.preAnim)) t2.preAnim = "";
                if (!RemoteWork.HasAnim(files, t2.anim))
                {
                    string sub = RemoteWork.FindSubstitute(t2, n => RemoteWork.HasAnim(files, n));
                    if (sub == null) continue;
                    t2.anim = sub;
                }
                kept.Add(t2);
            }
            string fault = RemoteWork.ClosureFault(kept);
            RemoteWork.plannedTransitions = kept.ToArray();
            RemoteWork.boxNavState = fault == null ? 2 : 0;
            o.Append("  test-only climbing grid: ").Append(kept.Count).Append(" moves, closure ").Append(fault ?? "ok").Append(", boxNavState=").Append(RemoteWork.boxNavState).Append('\n');
            r.Check(fault == null && kept.Count == 50, "50 moves, closure ok");
        }

        private static IEnumerator BuildLab(StringBuilder o, Report r)
        {
            GravitasToolkit.Core.Feature f = Kit.Feature("RemoteWork");
            r.Check(f != null && f.Active && !f.Broken, "RemoteWork active");
            for (int y = 1; y <= 14; y++) if (At(Q(ShaftX, y)) == null) Build("Ladder", Q(ShaftX, y), null);
            Ensure("GT", "DevGenerator", Q(1, 9), o);
            Ensure("T", "RemoteWorkTerminal", Q(4, 9), o);
            Ensure("GD1", "DevGenerator", Q(8, 12), o);
            Ensure("D1", "RemoteWorkerDock", Q(9, 9), o);
            Ensure("C1", "RockCrusher", Q(26, 14), o); Ensure("G1", "DevGenerator", Q(30, 17), o);
            Ensure("C2", "RockCrusher", Q(26, 1), o); Ensure("G2", "DevGenerator", Q(30, 4), o);
            yield return Kit.Frames(5);
            yield return Wire(Obj("GT"), Obj("T"));
            yield return Wire(Obj("GD1"), Obj("D1"));
            yield return Wire(Obj("G1"), Obj("C1"));
            yield return Wire(Obj("G2"), Obj("C2"));
            PlayerController.Instance.ActivateTool(SelectTool.Instance);
            Obj("D1").GetComponent<Storage>().Store(SpawnKg(SimHashes.Steel, Grid.PosToCell(Obj("D1")), 200f), true);
            PutStore(Obj("D1").GetComponent<Storage>(), SimHashes.CrudeOil, 40f);
            foreach (string k in new[] { "C1", "C2" }) Queue(Obj(k).GetComponent<ComplexFabricator>(), 0);
            Term.FutureDock = Dock;
            bool[] ok = new bool[1];
            yield return RunUntil(() => Dock.RemoteWorker != null, 20f, ok);
            yield return RunFor(4f);
            o.Append("  ladder cells ").Append(Enumerable.Range(1, 14).Count(y => At(Q(ShaftX, y)) != null)).Append("/14\n");
            o.Append("  ").Append(RobotLine()).Append('\n');
            r.Check(ok[0], "D1 made its Remote Worker");
            r.Check(Obj("D1").GetComponent<Operational>().IsOperational && Obj("T").GetComponent<Operational>().IsOperational, "dock and controller operational", Flags(Obj("D1")) + " / " + Flags(Obj("T")));
        }

        private static IEnumerator PickDupe(StringBuilder o, Report r)
        {
            MinionIdentity m = Op();
            if (m == null)
            {
                m = Kit.Dupes().Where(x => Db.Get().Amounts.Calories.Lookup(x) != null && !x.HasTag(GameTags.Minions.Models.Bionic))
                    .OrderBy(x => x.GetMyWorldId() == labWorld ? 0 : 1).ThenBy(x => x.GetProperName()).FirstOrDefault();
                if (!r.Require(m != null, "a standard Duplicant")) yield break;
                File.WriteAllText(DupeFile, m.GetProperName());
            }
            m.GetComponent<ChoreDriver>().StopChore();
            m.GetComponent<Navigator>().Stop();
            Storage carried = m.GetComponent<Storage>();
            foreach (GameObject it in carried.items.ToList())
                if (it != null && (it.GetComponent<ElementChunk>() != null || it.GetComponent<Edible>() != null)) { carried.Remove(it); Util.KDestroyGameObject(it); }
            int prev = m.GetMyWorldId();
            int cell = Q(6, 9);
            m.transform.SetPosition(Grid.CellToPos(cell, CellAlignment.Bottom, Grid.SceneLayer.Move));
            if (Grid.WorldIdx[cell] != prev) ClusterManager.Instance.MigrateMinion(m, Grid.WorldIdx[cell], prev);
            m.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
            FillDupe(m);
            Schedule s = ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>());
            if (s != null) for (int b = 0; b < s.GetBlocks().Count; b++) s.SetBlockGroup(b, Db.Get().ScheduleGroups.Worktime);
            ChoreConsumer cc = m.GetComponent<ChoreConsumer>();
            foreach (ChoreGroup g in Db.Get().ChoreGroups.resources) cc.SetPermittedByUser(g, g == Db.Get().ChoreGroups.MachineOperating);
            yield return Kit.Frames(3);
            o.Append("  operator ").Append(m.GetProperName()).Append(" at ").Append(XY(m.gameObject)).Append('\n');
        }

        private static void Status(StringBuilder o, Report r)
        {
            RemoteWorkerDock dock = Dock;
            o.Append("  ").Append(RobotLine()).Append('\n');
            foreach (string k in new[] { "C1", "C2" })
            {
                var t = Obj(k).GetComponent<IRemoteDockWorkTarget>();
                o.Append("  ").Append(k).Append(" @").Append(XY(Obj(k))).Append(" work cell ").Append(XY(t.Approachable.GetCell())).Append(" listed=").Append(dock.providers.Contains(t)).Append(" reachable=").Append(RemoteWork.Reachable(dock, t)).Append('\n');
            }
            o.Append("  terminal dock=").Append(Term.CurrentDock == null ? "none" : Term.CurrentDock.GetProperName()).Append(' ').Append(Flags(Obj("T"))).Append('\n');
            var ks = Obj("D1").GetComponent<KSelectable>().GetStatusItemGroup();
            if (ks != null) foreach (StatusItemGroup.Entry e in ks) o.Append("    ").Append(e.item.Id).Append(": ").Append(ToolkitProbe.Ui.StripTags(e.GetName())).Append(" || ").Append(ToolkitProbe.Ui.StripTags(e.item.GetTooltip(e.data)).Replace("\n", " / ")).Append('\n');
        }

        // ================================================================== trace

        private static GameObject traceRobot;
        private static readonly List<string> traceEvents = new List<string>();
        private static int addGravityCalls, stopCalls, goToCalls;

        private static string Caller(int skip)
        {
            var st = new System.Diagnostics.StackTrace(skip, false);
            var parts = new List<string>();
            for (int i = 0; i < st.FrameCount && parts.Count < 5; i++)
            {
                MethodBase m = st.GetFrame(i).GetMethod();
                if (m == null) continue;
                string n = m.DeclaringType?.Name + "." + m.Name;
                if (n.Contains("DMD<") || n.StartsWith("B14Test.")) continue;
                parts.Add(n);
            }
            return string.Join(" < ", parts.ToArray());
        }

        private static void AddGravity_Prefix(Transform transform)
        {
            if (traceRobot == null || transform == null || transform.gameObject != traceRobot) return;
            addGravityCalls++;
            if (traceEvents.Count < 60) traceEvents.Add("t=" + K(Now) + " AddGravity at " + XY(Grid.PosToCell(transform.position)) + " y=" + K(transform.position.y) + " by " + Caller(2));
        }

        private static void Stop_Prefix(Navigator __instance, bool arrived_at_destination)
        {
            if (traceRobot == null || __instance.gameObject != traceRobot) return;
            stopCalls++;
            if (traceEvents.Count < 60) traceEvents.Add("t=" + K(Now) + " Navigator.Stop(arrived=" + arrived_at_destination + ") at " + XY(__instance.gameObject) + " by " + Caller(2));
        }

        private static void GoTo_Prefix(Navigator __instance, KMonoBehaviour target)
        {
            if (traceRobot == null || __instance.gameObject != traceRobot) return;
            goToCalls++;
            if (traceEvents.Count < 60) traceEvents.Add("t=" + K(Now) + " Navigator.GoTo(" + (target == null ? "-" : target.name + "@" + XY(target.gameObject)) + ") from " + XY(__instance.gameObject) + " by " + Caller(2));
        }

        private static string Frame(Navigator nav, RemoteWorkerSM rob)
        {
            GameObject go = nav.gameObject;
            int cell = Grid.PosToCell(nav);
            var tr = nav.transitionDriver.GetTransition;
            var sb = new StringBuilder();
            sb.Append(XY(cell)).Append(' ').Append(nav.CurrentNavType).Append(" y=").Append(go.transform.position.y.ToString("0.000", Inv));
            sb.Append(nav.IsMoving() ? " mov" : " stop");
            sb.Append(" tr=").Append(tr == null ? "-" : tr.start + ">" + tr.end + " " + tr.x + "," + tr.y + (tr.isLooping ? " loop" : ""));
            var nodes = nav.path.nodes;
            sb.Append(" path=").Append(nodes == null ? -1 : nodes.Count);
            if (nodes != null) for (int i = 0; i < Math.Min(3, nodes.Count); i++) sb.Append(' ').Append(XY(nodes[i].cell)).Append('/').Append(nodes[i].navType.ToString()[0]);
            int res = nav.GetReservedCell();
            sb.Append(" tgt=").Append(nav.target == null ? "-" : XY(Grid.PosToCell(nav.target))).Append(" res=").Append(XY(res)).Append(" reach=").Append(Grid.IsValidCell(res) && nav.CanReach(res));
            bool grav = GameComps.Gravities.Has(go);
            sb.Append(" faller=").Append(GameComps.Fallers.Has(go) ? "Y" : "n").Append(" grav=").Append(grav ? "Y vy=" + K(GameComps.Gravities.GetData(GameComps.Gravities.GetHandle(go)).velocity.y) : "n");
            sb.Append(" sm=").Append(rob.smi.GetCurrentState()?.name).Append(" chore=").Append(rob.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id ?? "-");
            MinionIdentity op = Op();
            sb.Append(" op=").Append(op == null ? "-" : XY(op.gameObject) + "/" + (op.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id ?? "-"));
            return sb.ToString();
        }

        private static IEnumerator Trace(string fabKey, float seconds, StringBuilder o, Report r)
        {
            RemoteWorkerSM rob = Robot;
            if (!r.Require(rob != null, "robot")) yield break;
            Navigator nav = rob.GetComponent<Navigator>();
            traceRobot = rob.gameObject;
            traceEvents.Clear();
            addGravityCalls = stopCalls = goToCalls = 0;
            var h = new Harmony("b14.trace");
            h.Patch(AccessTools.Method(typeof(FallerComponents), "AddGravity"), prefix: new HarmonyMethod(typeof(B14Test), nameof(AddGravity_Prefix)));
            h.Patch(AccessTools.Method(typeof(Navigator), nameof(Navigator.Stop)), prefix: new HarmonyMethod(typeof(B14Test), nameof(Stop_Prefix)));
            h.Patch(AccessTools.Method(typeof(Navigator), nameof(Navigator.GoTo), new[] { typeof(KMonoBehaviour), typeof(IReadOnlyList<CellOffset>), typeof(NavTactic) }), prefix: new HarmonyMethod(typeof(B14Test), nameof(GoTo_Prefix)));
            int landed = 0;
            int handle = rob.Subscribe(1188683690, _ => { landed++; if (traceEvents.Count < 60) traceEvents.Add("t=" + K(Now) + " Landed at " + XY(traceRobot) + " y=" + K(traceRobot.transform.position.y)); });
            var lines = new List<string>();
            string last = null;
            int frames = 0, cellChanges = 0, gravFrames = 0, lastCell = Grid.PosToCell(nav);
            float minY = float.MaxValue, maxY = float.MinValue;
            try
            {
                Queue(Obj(fabKey).GetComponent<ComplexFabricator>(), 1);
                lines.Add("start " + RobotLine());
                SpeedControlScreen.Instance.SetSpeed(0);
                Kit.Unpause();
                float t0 = Now, deadline = Time.realtimeSinceStartup + 250f;
                while (Now - t0 < seconds && Time.realtimeSinceStartup < deadline)
                {
                    frames++;
                    string f = Frame(nav, rob);
                    int cell = Grid.PosToCell(nav);
                    if (cell != lastCell) { cellChanges++; lastCell = cell; }
                    if (GameComps.Gravities.Has(rob.gameObject)) gravFrames++;
                    minY = Mathf.Min(minY, rob.transform.position.y); maxY = Mathf.Max(maxY, rob.transform.position.y);
                    if (f != last && lines.Count < 1500) lines.Add("t=" + Now.ToString("0.00", Inv) + " " + f);
                    last = f;
                    yield return null;
                }
            }
            finally
            {
                Kit.Pause();
                h.UnpatchAll("b14.trace");
                rob.Unsubscribe(handle);
                traceRobot = null;
            }
            lines.Add("end " + RobotLine());
            lines.Add("events:");
            lines.AddRange(traceEvents);
            File.WriteAllLines(TraceFile, lines.ToArray());
            o.Append("  frames ").Append(frames).Append(" cell changes ").Append(cellChanges).Append(" frames with gravity ").Append(gravFrames).Append(" AddGravity calls ").Append(addGravityCalls)
                .Append(" Landed ").Append(landed).Append(" Stop ").Append(stopCalls).Append(" GoTo ").Append(goToCalls).Append(" y ").Append(K(minY)).Append("..").Append(K(maxY)).Append('\n');
            o.Append("  first events:\n");
            foreach (string e in traceEvents.Take(12)) o.Append("    ").Append(e).Append('\n');
            o.Append("  trace in ").Append(TraceFile).Append(" (").Append(lines.Count).Append(" lines)\n  ").Append(RobotLine()).Append('\n');
            Queue(Obj(fabKey).GetComponent<ComplexFabricator>(), 0);
        }

        /// <summary>Test-only workaround: the robot loses its Pickupable faller (as a Duplicant or Rover, which have Health).</summary>
        private static void NoFall(StringBuilder o)
        {
            RemoteWorkerSM rob = Robot;
            GameObject go = rob.gameObject;
            rob.GetComponent<Pickupable>().handleFallerComponents = false;
            if (GameComps.Gravities.Has(go)) GameComps.Gravities.Remove(go);
            if (GameComps.Fallers.Has(go)) GameComps.Fallers.Remove(go);
            o.Append("  ").Append(RobotLine()).Append('\n');
        }

        // ================================================================== jobs

        private static IEnumerator Job(string fabKey, float max, StringBuilder o, Report r)
        {
            RemoteWorkerDock dock = Dock;
            var fab = Obj(fabKey).GetComponent<ComplexFabricator>();
            ComplexRecipe rc = CrushRecipe(fab);
            Refill();
            Queue(fab, 1);
            float t0 = Now;
            bool worked = false, lost = false;
            float maxDy = 0f, firstWork = -1f;
            int flips = 0, gravFrames = 0, last = -1, lastFlipFrame = -1, quickFlips = 0;
            var navs = new HashSet<string>();
            string op = null;
            bool[] ok = new bool[1];
            yield return RunUntil(() => worked && fab.GetRecipeQueueCount(rc) == 0 && !dock.RemoteWorker.ActivelyWorking && Term.worker == null && dock.RemoteWorker.Docked, max, ok, () =>
            {
                RemoteWorkerSM rob = dock.RemoteWorker;
                if (rob == null) return;
                if (rob.ActivelyWorking && rob.GetComponent<WorkerBase>().GetState() == WorkerBase.State.Working) { worked = true; if (firstWork < 0) firstWork = Now - t0; }
                maxDy = Mathf.Max(maxDy, Mathf.Abs(rob.transform.position.y - dock.transform.position.y));
                navs.Add(rob.GetComponent<Navigator>().CurrentNavType.ToString());
                if (rob.smi.GetCurrentState()?.name?.Contains("lost") == true) lost = true;
                if (GameComps.Gravities.Has(rob.gameObject)) gravFrames++;
                int c = Grid.PosToCell(rob);
                if (c != last) { flips++; if (lastFlipFrame == Time.frameCount - 1) quickFlips++; lastFlipFrame = Time.frameCount; last = c; }
                if (Term.worker != null) op = Term.worker.name;
            });
            o.Append("  job ").Append(fabKey).Append(": done=").Append(ok[0]).Append(" worked=").Append(worked).Append(" in ").Append(K(Now - t0)).Append(" game s (first work at ").Append(K(firstWork))
                .Append(" s) operator ").Append(op).Append(" navs ").Append(string.Join(",", navs.ToArray())).Append(" max dy ").Append(K(maxDy)).Append(" lost=").Append(lost)
                .Append(" cell changes ").Append(flips).Append(" (consecutive-frame ").Append(quickFlips).Append(") gravity frames ").Append(gravFrames).Append('\n');
            o.Append("  ").Append(RobotLine()).Append('\n');
            r.Check(ok[0] && worked, fabKey + ": job done by the robot and robot back in its dock");
            r.Check(navs.Contains("Ladder") && maxDy >= 4.5f, fabKey + ": robot climbed (dy " + K(maxDy) + ")");
            r.Check(!lost, fabKey + ": never lost");
            r.Check(quickFlips < 5, fabKey + ": no per-frame cell flipping", quickFlips.ToString());
            if (!ok[0]) Queue(fab, 0);
        }

        private static IEnumerator Mid(string fabKey, StringBuilder o, Report r)
        {
            RemoteWorkerDock dock = Dock;
            Queue(Obj(fabKey).GetComponent<ComplexFabricator>(), 1);
            Refill();
            bool[] ok = new bool[1];
            float y0 = dock.transform.position.y;
            bool up = fabKey == "C1";
            yield return RunUntil(() =>
            {
                Navigator n = dock.RemoteWorker.GetComponent<Navigator>();
                float dy = n.transform.position.y - y0;
                return n.CurrentNavType == NavType.Ladder && (up ? dy > 2.2f : dy < -3.2f) && Math.Abs(n.transform.position.x - (labX + ShaftX + 0.5f)) < 0.1f;
            }, 120f, ok, null, 1);
            Kit.Deselect();
            CameraController.Instance.SnapTo(dock.RemoteWorker.transform.position + new Vector3(0, 0.5f, 0), 6f);
            yield return Kit.Frames(6);
            o.Append("  mid-ladder=").Append(ok[0]).Append(' ').Append(RobotLine()).Append(" screen ").Append(Kit.ScreenOf(dock.RemoteWorker.transform.position)).Append('\n');
            r.Check(ok[0], "robot mid-ladder");
        }

        private static IEnumerator Work(string fabKey, StringBuilder o, Report r)
        {
            RemoteWorkerDock dock = Dock;
            Queue(Obj(fabKey).GetComponent<ComplexFabricator>(), 1);
            Refill();
            bool[] ok = new bool[1];
            yield return RunUntil(() => dock.RemoteWorker.ActivelyWorking && dock.RemoteWorker.GetComponent<WorkerBase>().GetState() == WorkerBase.State.Working, 150f, ok);
            yield return RunFor(1f);
            Kit.Deselect();
            CameraController.Instance.SnapTo(dock.RemoteWorker.transform.position + new Vector3(0, 0.5f, 0), 6f);
            yield return Kit.Frames(6);
            o.Append("  working=").Append(ok[0]).Append(' ').Append(RobotLine()).Append(" screen ").Append(Kit.ScreenOf(dock.RemoteWorker.transform.position)).Append('\n');
            r.Check(ok[0], "robot working at " + fabKey);
        }

        private static void After(StringBuilder o, Report r)
        {
            o.Append("  ").Append(RobotLine()).Append('\n');
            RemoteWorkerSM rob = Robot;
            if (!r.Require(rob != null, "robot after load")) return;
            Navigator nav = rob.GetComponent<Navigator>();
            r.Check(nav.NavGridName == "GravitasToolkitRemoteWorkerNavGrid", "robot on the climbing grid after load", nav.NavGridName);
            r.Check(nav.CurrentNavType == NavType.Ladder && Grid.HasLadder[Grid.PosToCell(nav)], "robot still on the ladder in nav type Ladder", nav.CurrentNavType + " ladder=" + Grid.HasLadder[Grid.PosToCell(nav)]);
            r.Check(!GameComps.Fallers.Has(rob.gameObject) && !GameComps.Gravities.Has(rob.gameObject), "no faller and no gravity on the robot");
        }

        private static IEnumerator Watch(float seconds, StringBuilder o, Report r, string label)
        {
            RemoteWorkerSM rob = Robot;
            Navigator nav = rob.GetComponent<Navigator>();
            int last = Grid.PosToCell(nav), changes = 0, quick = 0, lastFrame = -1, gravFrames = 0;
            var seen = new List<string>();
            string prev = null;
            SpeedControlScreen.Instance.SetSpeed(0);
            Kit.Unpause();
            float t0 = Now, deadline = Time.realtimeSinceStartup + 200f;
            while (Now - t0 < seconds && Time.realtimeSinceStartup < deadline)
            {
                if (rob == null) break;
                int c = Grid.PosToCell(nav);
                if (c != last) { changes++; if (lastFrame == Time.frameCount - 1) quick++; lastFrame = Time.frameCount; last = c; }
                if (GameComps.Gravities.Has(rob.gameObject)) gravFrames++;
                string s = XY(c) + " " + nav.CurrentNavType + " " + rob.smi.GetCurrentState()?.name + (GameComps.Gravities.Has(rob.gameObject) ? " FALLING" : "");
                if (s != prev && seen.Count < 40) seen.Add("t=" + K(Now - t0) + " " + s);
                prev = s;
                yield return null;
            }
            Kit.Pause();
            o.Append("  watch ").Append(K(seconds)).Append(" s: cell changes ").Append(changes).Append(" (consecutive-frame ").Append(quick).Append(") gravity frames ").Append(gravFrames).Append('\n');
            foreach (string s in seen) o.Append("    ").Append(s).Append('\n');
            o.Append("  ").Append(RobotLine()).Append('\n');
            r.Check(quick < 5, (label ?? "watch") + ": no per-frame cell flipping", quick.ToString());
        }

        private static IEnumerator Decon(string dys, StringBuilder o, Report r)
        {
            RemoteWorkerSM rob = Robot;
            int at = Grid.PosToCell(rob);
            var cells = dys.Split(',').Select(s => Grid.OffsetCell(at, 0, int.Parse(s))).ToList();
            o.Append("  before: ").Append(RobotLine()).Append('\n');
            foreach (int cell in cells)
            {
                GameObject ladder = At(cell);
                o.Append("  removing ").Append(ladder == null ? "nothing" : ladder.PrefabID().Name).Append(" at ").Append(XY(cell)).Append('\n');
                if (!r.Require(ladder != null && ladder.PrefabID().Name == "Ladder", "a ladder cell at " + XY(cell))) yield break;
                Util.KDestroyGameObject(ladder);
            }
            yield return Watch(25f, o, r, "decon " + dys);
            Navigator nav = rob.GetComponent<Navigator>();
            int now = Grid.PosToCell(nav);
            bool valid = nav.NavGrid.NavTable.IsValid(now, nav.CurrentNavType);
            r.Check(valid, "decon " + dys + ": robot stands where its nav type is valid", XY(now) + " " + nav.CurrentNavType);
            r.Check(!GameComps.Gravities.Has(rob.gameObject), "decon " + dys + ": not falling any more");
            // Put the ladder back for later steps.
            foreach (int cell in cells) if (At(cell) == null) Build("Ladder", cell, o);
            yield return RunFor(2f);
        }

        // ================================================================== display, farm

        private static void Reach(StringBuilder o, Report r)
        {
            RangeVisualizer rv = Obj("D1").GetComponent<RangeVisualizer>();
            o.Append("  range x").Append(rv.RangeMin.x).Append("..").Append(rv.RangeMax.x).Append(" y").Append(rv.RangeMin.y).Append("..").Append(rv.RangeMax.y).Append(" los=").Append(rv.TestLineOfSight)
                .Append(" BoxReach=").Append(RemoteWork.BoxReach).Append(" Height=").Append(RemoteWork.Height).Append(" text: ").Append(RemoteWork.ReachText()).Append('\n');
            r.Check(RemoteWork.BoxReach && rv.RangeMin.y == -RemoteWork.Height && rv.RangeMax.y == RemoteWork.Height && !rv.TestLineOfSight, "dock range display is the box");
        }

        private static IEnumerator Show(StringBuilder o)
        {
            Kit.Select(Obj("D1"));
            CameraController.Instance.SnapTo(new Vector3(labX + W / 2f, labY + H / 2f, CameraController.Instance.transform.position.z), 14f);
            yield return Kit.Frames(10);
            o.Append("  dock selected, camera on lab\n");
        }

        private static IEnumerator Farm(StringBuilder o, Report r)
        {
            RemoteWorkerDock dock = Dock;
            GameObject pb = Ensure("PB", "PlanterBox", Q(10, 9), o);
            var plot = pb.GetComponent<PlantablePlot>();
            if (plot.Occupant == null) plot.ForceDeposit(Spawn("BasicSingleHarvestPlantSeed", Grid.PosToCell(pb)));
            yield return RunFor(1f);
            GameObject pl = plot.Occupant;
            if (!r.Require(pl != null, "plant in the planter")) yield break;
            pl.GetComponent<Growing>().OverrideMaturityLevel(1f);
            yield return RunFor(1f);
            if (!pl.GetComponent<Harvestable>().CanBeHarvested) pl.GetComponent<Harvestable>().SetCanBeHarvested(true);
            pl.GetComponent<HarvestDesignatable>().SetHarvestWhenReady(true);
            pl.GetComponent<HarvestDesignatable>().MarkForHarvest();
            Refill();
            StandardWorker rob = dock.RemoteWorker.GetComponent<StandardWorker>();
            KBatchedAnimController ctl = rob.GetComponent<KBatchedAnimController>();
            bool[] ok = new bool[1];
            yield return RunUntil(() => rob.GetState() == WorkerBase.State.Working && rob.GetWorkable() is Harvestable, 150f, ok);
            yield return RunFor(1.2f);
            KAnim.Anim a = ctl.GetCurrentAnim();
            Kit.Deselect();
            CameraController.Instance.SnapTo(rob.transform.position + new Vector3(0, 0.5f, 0), 5f);
            yield return Kit.Frames(6);
            o.Append("  harvesting=").Append(ok[0]).Append(" anim=").Append(a?.name).Append(" file=").Append(a?.animFile?.name).Append(" screen ").Append(Kit.ScreenOf(rob.transform.position)).Append('\n');
            r.Check(ok[0] && a != null && a.name.StartsWith("working") && a.animFile != null && a.animFile.name == "anim_interacts_planttender_kanim", "robot plays the plant-tending working animation while harvesting");
        }
    }
}
