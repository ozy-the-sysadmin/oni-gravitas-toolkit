// Batch 15 (2026-11-19): Pantry rot bonus as an OnDirty listener, GymSchedule/RobotBoosters save brackets on
// SaveLoader.PrepSaveFile / Game.Save(BinaryWriter) with McCore's save paths, FpsCounter/PerfMonitor removal, Feature.cs.
// arg: ';'-separated steps. State: %TEMP%\ToolkitProbe\b15.txt holds CELLS only (Pantry row origin, robot cell), never ids;
// delete it before a new launch (pantry:find and gym:setup / rb:setup rewrite it).
// Steps:
//   feat                 feature list (count, names, on/off/broken/conflict), ApplyOptions without exception, GravitasToolkit patch owners
//   opts                 config.json keys vs Options.Instance values (unknown keys listed; known ones must match)
//   pause | unpause | run:<game s> | wait:<real s>
//   pantry:find          picks a Neutral room (oxygen, 20..56 cells, a door on its edge), builds DevGenerator + 2 Refrigerators +
//                        Ration Box on one floor row, wires them, checks the room becomes a Pantry (tries up to 12 rooms)
//   pantry:food          stores a 5-unit Meal Lice stack in F1, F2 and RB, drops one on the room floor
//   pantry:rates         rot delta, Pantry modifier count and tooltip line for every test food item
//   pantry:unpower       F1 off (Operational flag) -> rates -> F1 back on
//   pantry:drop          F2's stack dropped: modifier gone at once / after 1 s; stored again
//   pantry:take          2 units taken from F1's stack (split): part has none, rest keeps one
//   pantry:merge         a fresh stack stored into F1 merges: one Pantry line, x0.85
//   pantry:opt           MoreRoomsPantry off: all gone within 1 s, outside rates; back on
//   pantry:door          removes a door of the room: time until the room type changes and the modifiers go; door rebuilt
//   pantry:decon         F2 deconstructed with food inside: dropped food loses the modifier; F2 rebuilt and refilled
//   pantry:state         one line per test food item (also after a reload: items found in the Pantry storages)
//   gym:setup            schedule "B15 Exercise" (16 Exercise hours from the current one), 3 reachable Duplicants nearest a Gym wheel
//   gym:state            the schedule's hours, each test Duplicant's chore / exercising flag / schedule block
//   gym:wait:<s>         runs until a test Duplicant is exercising on a Gym wheel
//   rb:setup             a robot with a booster slot (existing, else a Biobot is spawned next to a Duplicant); booster stored and adopted
//   rb:state             the robot's slot: chosen, installed, where the booster is, Digging attribute, status
//   save:<name>          SaveLoader.Instance.Save(ToolkitTest\<name>.sav) and the in-memory state right after
//   auto:<name>          Game.StartDelayedSave(<name>, isAutoSave) while running; per-frame watch of Exercise blocks reading Work
//                        and of the test Duplicants' chores until the file is written
//   failsave             PrepSaveFile called alone (a save that never reached Game.Save): leftover swap/move reported
//   patches              GravitasToolkit-owned patches on PauseScreen.ConfigureButtonInfos / App.LoadScene, any GravitasToolkit.Perf* owner,
//                        pause-menu button texts
// Entry point: ToolkitTests.B15Test.Load <name> (LoadScreen.DoLoad of a ToolkitTest save, pause first).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class B15Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static string StateFile => Path.Combine(Dir, "b15.txt");
        private static string SaveDir => Kit.SaveDir;
        private const string SchedName = "B15 Exercise";
        private const string FoodId = "BasicPlantFood";

        private static Dictionary<string, string> state = new Dictionary<string, string>();

        public static string Load(string arg)
        {
            string path = SaveDir + arg + ".sav";
            if (!File.Exists(path)) return "ERR no " + path + "\nRESULT FAIL";
            if (!SpeedControlScreen.Instance.IsPaused) return "ERR pause first\nRESULT FAIL";
            LoadScreen.DoLoad(path);
            return "loading " + path + "\nRESULT PASS 1/1";
        }

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B15 " + arg, o);
            LoadState();
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0])
                {
                    case "feat": Feat(o, r); break;
                    case "opts": Opts(o, r); break;
                    case "pause": Kit.Pause(); yield return Kit.Frames(2); break;
                    case "unpause": Kit.Unpause(); yield return Kit.Frames(2); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "wait": e = Kit.RealSeconds(F(p[1])); break;
                    case "pantry": e = Pantry(p, o, r); break;
                    case "gym": e = Gym(p, o, r); break;
                    case "rb": e = Rb(p, o, r); break;
                    case "save": Save(p[1], o, r); break;
                    case "auto": e = Auto(p[1], o, r); break;
                    case "failsave": FailSave(o, r); break;
                    case "patches": Patches(o, r); break;
                    default: r.Check(false, "known step " + step); break;
                }
                if (e != null) yield return e;
            }
            SaveState();
            r.Summary();
        }

        // ================================================================== helpers

        private static float F(string s) => float.Parse(s, Inv);
        private static string K(float v) => v.ToString("0.####", Inv);

        private static void LoadState()
        {
            state = new Dictionary<string, string>();
            if (!File.Exists(StateFile)) return;
            foreach (string line in File.ReadAllLines(StateFile))
            {
                int i = line.IndexOf('=');
                if (i > 0) state[line.Substring(0, i)] = line.Substring(i + 1);
            }
        }

        private static void SaveState()
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(StateFile, state.Select(kv => kv.Key + "=" + kv.Value).ToArray());
        }

        private static int SInt(string key) => state.TryGetValue(key, out string v) ? int.Parse(v, Inv) : -1;

        private static IEnumerator RunFor(float s)
        {
            bool was = Kit.Paused;
            Kit.Unpause();
            yield return Kit.GameSeconds(s, s * 3f + 20f);
            if (was) Kit.Pause();
            yield return Kit.Frames(2);
        }

        private static void SetOpt(string name, string value, StringBuilder o)
        {
            var opts = GravitasToolkit.Core.Options.Instance;
            PropertyInfo p = opts.GetType().GetProperty(name);
            object v = p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, value) : Convert.ChangeType(value, p.PropertyType, Inv);
            p.SetValue(opts, v);
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            if (o != null) o.Append("  option ").Append(name).Append(" = ").Append(p.GetValue(opts)).Append('\n');
        }

        private static GameObject BuildingAt(int cell) => Grid.IsValidCell(cell) ? Grid.Objects[cell, (int)ObjectLayer.Building] : null;

        private static GameObject Spawn(string id, int cell)
        {
            GameObject go = GameUtil.KInstantiate(Assets.GetPrefab(new Tag(id)), Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
            go.SetActive(true);
            return go;
        }

        private static List<string> StatusAll(GameObject go)
        {
            var list = new List<string>();
            KSelectable sel = go == null ? null : go.GetComponent<KSelectable>();
            StatusItemGroup g = sel == null ? null : sel.GetStatusItemGroup();
            if (g == null) return list;
            foreach (StatusItemGroup.Entry en in g) list.Add(ToolkitProbe.Ui.StripTags(en.GetName()));
            return list;
        }

        // ================================================================== features, options, patches

        private static void Feat(StringBuilder o, Report r)
        {
            var all = GravitasToolkit.Core.FeatureRegistry.All;
            o.Append("  features: ").Append(all.Count).Append('\n');
            foreach (var f in all)
                o.Append("    ").Append(f.Id).Append(f.Broken ? " BROKEN" : f.Wanted ? " on" : " off").Append(f.ConflictWith != null ? " conflict=" + f.ConflictWith : "").Append(f.Active ? " active" : "").Append('\n');
            r.Equal(60, all.Count, "60 features registered");
            r.Check(!all.Any(f => f.Id == "FpsCounter" || f.Id == "PerfMonitor"), "no FpsCounter / PerfMonitor feature");
            r.Check(!all.Any(f => f.Broken), "no feature broken", string.Join(",", all.Where(f => f.Broken).Select(f => f.Id).ToArray()));
            r.Check(Type.GetType("GravitasToolkit.Features.FpsCounter, GravitasToolkit") == null && Type.GetType("GravitasToolkit.Features.PerfMonitor, GravitasToolkit") == null
                && Type.GetType("GravitasToolkit.Features.PerfSession, GravitasToolkit") == null, "no FpsCounter / PerfMonitor / PerfSession type in GravitasToolkit.dll");
            Exception ex = null;
            try { GravitasToolkit.Core.FeatureRegistry.ApplyOptions(); } catch (Exception e) { ex = e; }
            r.Check(ex == null, "FeatureRegistry.ApplyOptions() without exception", ex?.ToString());
        }

        private static void Opts(StringBuilder o, Report r)
        {
            string path = Kit.GravitasToolkitConfig;
            var jo = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path));
            var opts = GravitasToolkit.Core.Options.Instance;
            var unknown = new List<string>();
            int same = 0;
            var diff = new List<string>();
            foreach (var prop in jo.Properties())
            {
                PropertyInfo pi = opts.GetType().GetProperty(prop.Name);
                if (pi == null || pi.GetCustomAttribute<Newtonsoft.Json.JsonPropertyAttribute>() == null) { unknown.Add(prop.Name + "=" + prop.Value.ToString(Newtonsoft.Json.Formatting.None)); continue; }
                object mine = pi.GetValue(opts);
                string a = Newtonsoft.Json.JsonConvert.SerializeObject(mine);
                string b = prop.Value.ToString(Newtonsoft.Json.Formatting.None);
                if (a == b) same++; else diff.Add(prop.Name + " file=" + b + " mem=" + a);
            }
            o.Append("  keys in file not in Options: ").Append(string.Join(", ", unknown.ToArray())).Append('\n');
            o.Append("  known keys equal in memory: ").Append(same).Append("; different: ").Append(string.Join(" | ", diff.ToArray())).Append('\n');
            r.Check(diff.Count == 0, "every known option in config.json has its file value in memory (no reset)");
        }

        private static void Patches(StringBuilder o, Report r)
        {
            MethodBase pause = AccessTools.Method(typeof(PauseScreen), "ConfigureButtonInfos");
            MethodBase load = AccessTools.Method(typeof(App), nameof(App.LoadScene));
            foreach (var m in new[] { pause, load })
            {
                Patches info = Harmony.GetPatchInfo(m);
                string owners = info == null ? "none" : string.Join(", ", info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers).Concat(info.Transpilers)
                    .Select(x => x.owner + ":" + x.PatchMethod.DeclaringType.FullName + "." + x.PatchMethod.Name).ToArray());
                o.Append("  ").Append(m.DeclaringType.Name).Append('.').Append(m.Name).Append(": ").Append(owners).Append('\n');
                bool ours = info != null && info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers).Concat(info.Transpilers)
                    .Any(x => x.owner.Contains("GravitasToolkit") || x.PatchMethod.DeclaringType.Assembly.GetName().Name == "GravitasToolkit");
                r.Check(!ours, "no GravitasToolkit patch on " + m.DeclaringType.Name + "." + m.Name);
            }
            var perfOwners = new HashSet<string>();
            int tkPatched = 0;
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(m);
                foreach (string ow in info.Owners)
                {
                    if (ow.StartsWith("GravitasToolkit.Perf", StringComparison.Ordinal)) perfOwners.Add(ow);
                    if (ow == "GravitasToolkit") tkPatched++;
                }
            }
            o.Append("  methods patched by GravitasToolkit: ").Append(tkPatched).Append('\n');
            r.Check(perfOwners.Count == 0, "no GravitasToolkit.Perf* Harmony owner", string.Join(",", perfOwners.ToArray()));
            if (PauseScreen.Instance != null && PauseScreen.Instance.buttons != null)
                o.Append("  pause menu buttons: ").Append(string.Join(" | ", PauseScreen.Instance.buttons.Where(b => b != null).Select(b => b.text).ToArray())).Append('\n');
            else o.Append("  pause menu not built yet\n");
        }

        // ================================================================== Pantry

        private static int RowX => SInt("px");
        private static int RowY => SInt("py");
        private static int RowW => SInt("pw");
        private static int C(int dx) => Grid.XYToCell(RowX + dx, RowY);
        // Layout: F1 (x,y), F2 (x+1,y), Ration Box (x+2..x+3,y), DevGenerator (x,y+2), wire gen -> F1 -> F2.
        private static GameObject F1 => BuildingAt(C(0));
        private static GameObject F2 => BuildingAt(C(1));
        private static GameObject RB => BuildingAt(C(2));

        private static readonly List<GameObject> tracked = new List<GameObject>();

        private static bool PantryOk(Report r)
        {
            bool ok = RowX > 0 && RowY > 0 && F1 != null && F1.PrefabID().Name == "Refrigerator";
            if (!ok) r.Check(false, "Pantry lab known (run pantry:find first)", "origin " + RowX + "," + RowY);
            return ok;
        }

        private static string RoomAt(int cell)
        {
            CavityInfo cav = Game.Instance.roomProber.GetCavityForCell(cell);
            return cav?.room?.roomType?.Id ?? "-";
        }

        private static IEnumerator Settle()
        {
            Game.Instance.roomProber.Refresh();
            yield return RunFor(1.2f);
            Game.Instance.roomProber.Refresh();
            yield return Kit.Frames(3);
        }

        private static bool IsDoor(GameObject go) => go != null && go.GetComponent<Door>() != null;

        private static List<int> DoorCells(CavityInfo cav)
        {
            var set = new HashSet<int>();
            foreach (int c in cav.cells)
                foreach (int n in new[] { Grid.CellLeft(c), Grid.CellRight(c), Grid.CellAbove(c), Grid.CellBelow(c) })
                    if (Grid.IsValidCell(n) && IsDoor(BuildingAt(n))) set.Add(Grid.PosToCell(BuildingAt(n)));
            return set.ToList();
        }

        private static IEnumerator PantryFind(StringBuilder o, Report r)
        {
            RoomType neutral = Db.Get().RoomTypes.Neutral;
            var worldsWithDupes = new HashSet<int>(Kit.Dupes().Select(m => m.GetMyWorldId()));
            var candidates = new List<KeyValuePair<CavityInfo, int>>();
            foreach (Room room in Game.Instance.roomProber.rooms)
            {
                CavityInfo cav = room.cavity;
                if (room.roomType != neutral || cav == null || cav.NumCells < 20 || cav.NumCells > 56) continue;
                int w = Grid.WorldIdx[cav.cells[0]];
                if (!worldsWithDupes.Contains(w)) continue;
                int oxy = cav.cells.Count(c => Grid.Element[c].id == SimHashes.Oxygen);
                if (oxy < cav.NumCells * 0.8f) continue;
                float t = cav.cells.Average(c => Grid.Temperature[c]);
                if (t < 285f || t > 310f) continue;
                if (DoorCells(cav).Count == 0) continue;
                candidates.Add(new KeyValuePair<CavityInfo, int>(cav, oxy));
            }
            o.Append("  candidate rooms: ").Append(candidates.Count).Append('\n');
            BuildingDef genDef = Assets.GetBuildingDef("DevGenerator"), frDef = Assets.GetBuildingDef("Refrigerator"), rbDef = Assets.GetBuildingDef("RationBox");
            int tries = 0;
            foreach (var kv in candidates)
            {
                CavityInfo cav = kv.Key;
                // A floor row of 4 free cells inside the room, two cells high (F1, F2, RB), and a free cell above F1 (generator).
                var cells = new HashSet<int>(cav.cells);
                int fx = -1, fy = -1;
                foreach (int c in cav.cells.OrderBy(c => Grid.CellToXY(c).y).ThenBy(c => Grid.CellToXY(c).x))
                {
                    Vector2I xy = Grid.CellToXY(c);
                    bool ok = true;
                    for (int dx = 0; dx < 4 && ok; dx++)
                    {
                        int a = Grid.XYToCell(xy.x + dx, xy.y), b = Grid.XYToCell(xy.x + dx, xy.y + 1), below = Grid.XYToCell(xy.x + dx, xy.y - 1);
                        ok = cells.Contains(a) && cells.Contains(b) && Grid.Solid[below] && BuildingAt(a) == null && BuildingAt(b) == null;
                    }
                    int g = Grid.XYToCell(xy.x, xy.y + 2);
                    ok = ok && cells.Contains(g) && BuildingAt(g) == null;
                    if (ok) { fx = xy.x; fy = xy.y; break; }
                }
                if (fx < 0) continue;
                if (++tries > 12) break;
                int c0 = Grid.XYToCell(fx, fy), cg = Grid.XYToCell(fx, fy + 2);
                string why = null;
                bool placeable = genDef.IsValidPlaceLocation(null, cg, Orientation.Neutral, out why)
                    && frDef.IsValidPlaceLocation(null, c0, Orientation.Neutral, out why) && frDef.IsValidBuildLocation(null, c0, Orientation.Neutral, false, out why)
                    && frDef.IsValidPlaceLocation(null, Grid.XYToCell(fx + 1, fy), Orientation.Neutral, out why) && frDef.IsValidBuildLocation(null, Grid.XYToCell(fx + 1, fy), Orientation.Neutral, false, out why)
                    && rbDef.IsValidPlaceLocation(null, Grid.XYToCell(fx + 2, fy), Orientation.Neutral, out why) && rbDef.IsValidBuildLocation(null, Grid.XYToCell(fx + 2, fy), Orientation.Neutral, false, out why);
                if (!placeable) { o.Append("  room at ").Append(fx).Append(',').Append(fy).Append(" not placeable: ").Append(why).Append('\n'); continue; }
                var built = new List<GameObject>();
                built.Add(Kit.SpawnBuilding("DevGenerator", cg, out _));
                built.Add(Kit.SpawnBuilding("Refrigerator", c0, out _));
                built.Add(Kit.SpawnBuilding("Refrigerator", Grid.XYToCell(fx + 1, fy), out _));
                built.Add(Kit.SpawnBuilding("RationBox", Grid.XYToCell(fx + 2, fy), out _));
                yield return Settle();
                string type = RoomAt(Grid.XYToCell(fx + 1, fy + 1));
                o.Append("  room ").Append(fx).Append(',').Append(fy).Append(" world ").Append(Grid.WorldIdx[c0]).Append(" cells ").Append(cav.NumCells).Append(" -> ").Append(type).Append('\n');
                if (type == "GravitasToolkit_Pantry")
                {
                    state["px"] = fx.ToString(Inv); state["py"] = fy.ToString(Inv); state["pw"] = Grid.WorldIdx[c0].ToString(Inv);
                    CavityInfo now = Game.Instance.roomProber.GetCavityForCell(Grid.XYToCell(fx + 1, fy + 1));
                    List<int> doors = DoorCells(now);
                    state["door"] = doors[0].ToString(Inv);
                    o.Append("  doors on the edge: ").Append(string.Join(",", doors.Select(d => BuildingAt(d).PrefabID().Name + "@" + d).ToArray()))
                        .Append(" element ").Append(Grid.Element[Grid.XYToCell(fx + 1, fy)].id).Append(" / above ").Append(Grid.Element[Grid.XYToCell(fx + 1, fy + 2)].id)
                        .Append(" temp ").Append(K(Grid.Temperature[Grid.XYToCell(fx + 1, fy)] - 273.15f)).Append(" C\n");
                    // Wire the generator to both fridges along the row (power input cells are the fridges' own floor cells).
                    if (ClusterManager.Instance.activeWorldId != Grid.WorldIdx[c0]) { ClusterManager.Instance.SetActiveWorld(Grid.WorldIdx[c0]); yield return Kit.Frames(5); }
                    CameraController.Instance.SnapTo(new Vector3(fx + 3f, fy + 1.5f, CameraController.Instance.transform.position.z), 9f);
                    yield return Kit.Frames(5);
                    var wire = new List<int> { cg, Grid.XYToCell(fx, fy + 1), c0, Grid.XYToCell(fx + 1, fy) };
                    yield return Kit.DragUtility("Wire", wire);
                    PlayerController.Instance.ActivateTool(SelectTool.Instance);
                    yield return RunFor(2f);
                    r.Check(F1.GetComponent<Operational>().IsActive && F2.GetComponent<Operational>().IsActive, "both fridges powered and active",
                        "F1 " + F1.GetComponent<Operational>().IsActive + " F2 " + F2.GetComponent<Operational>().IsActive + " wire cells " + string.Join(",", wire.Select(i => (Grid.Objects[i, (int)ObjectLayer.Wire] != null).ToString()).ToArray()));
                    foreach (GameObject f in new[] { F1, F2, RB }) f.GetComponent<TreeFilterable>()?.UpdateFilters(new HashSet<Tag>());
                    o.Append("  F1 status: ").Append(string.Join(" | ", StatusAll(F1).ToArray())).Append('\n');
                    r.Check(true, "Pantry lab built at " + fx + "," + fy);
                    yield break;
                }
                foreach (GameObject b in built) if (b != null) b.GetComponent<Deconstructable>()?.ForceDestroyAndGetMaterials();
                yield return Settle();
            }
            r.Check(false, "found a room that becomes a Pantry", tries + " tried");
        }

        /// <summary>The test food items: everything rottable in the three storages, plus loose Meal Lice in the room.</summary>
        private static List<KeyValuePair<string, GameObject>> FoodItems()
        {
            var list = new List<KeyValuePair<string, GameObject>>();
            foreach (var kv in new[] { new KeyValuePair<string, GameObject>("F1", F1), new KeyValuePair<string, GameObject>("F2", F2), new KeyValuePair<string, GameObject>("RB", RB) })
            {
                if (kv.Value == null) continue;
                foreach (GameObject it in kv.Value.GetComponent<Storage>().items)
                    if (it != null && Db.Get().Amounts.Rot.Lookup(it) != null) list.Add(new KeyValuePair<string, GameObject>(kv.Key, it));
            }
            CavityInfo cav = Game.Instance.roomProber.GetCavityForCell(Grid.XYToCell(RowX + 1, RowY + 1));
            foreach (Pickupable pk in Components.Pickupables.Items)
            {
                if (pk == null || pk.storage != null || pk.PrefabID().Name != FoodId) continue;
                int c = Grid.PosToCell(pk);
                if (cav != null && cav.cells.Contains(c)) list.Add(new KeyValuePair<string, GameObject>("floor", pk.gameObject));
            }
            foreach (GameObject t in tracked)
                if (t != null && !list.Any(x => x.Value == t)) list.Add(new KeyValuePair<string, GameObject>("tracked", t));
            return list;
        }

        private static int PantryCount(GameObject food)
        {
            AmountInstance rot = Db.Get().Amounts.Rot.Lookup(food);
            if (rot == null) return -1;
            int n = 0;
            var mods = rot.deltaAttribute.Modifiers;
            for (int i = 0; i < mods.Count; i++) if (mods[i] == MoreRooms.pantryRotModifier) n++;
            return n;
        }

        private static float Delta(GameObject food) => Db.Get().Amounts.Rot.Lookup(food).deltaAttribute.GetTotalValue();

        private static string FoodLine(string where, GameObject food)
        {
            AmountInstance rot = Db.Get().Amounts.Rot.Lookup(food);
            string tip = rot.GetTooltip() ?? "";
            bool tipLine = tip.Split('\n').Any(l => l.Contains("Pantry"));
            Pickupable pk = food.GetComponent<Pickupable>();
            return where + " #" + food.GetInstanceID() + " units " + K(food.GetComponent<PrimaryElement>().Units) + " delta " + K(Delta(food)) + " pantryMods " + PantryCount(food)
                + " tooltipLine " + tipLine + " refrig " + Rottable.RefrigerationLevel(food.GetSMI<Rottable.Instance>()) + " atm " + Rottable.AtmosphereQuality(food.GetSMI<Rottable.Instance>())
                + " storage " + (pk.storage == null ? "none" : pk.storage.name) + " attached " + MoreRooms.PantryFood.Attached.ContainsKey(food);
        }

        private static void FoodState(StringBuilder o)
        {
            foreach (var kv in FoodItems()) o.Append("  ").Append(FoodLine(kv.Key, kv.Value)).Append('\n');
            o.Append("  room ").Append(RoomAt(Grid.XYToCell(RowX + 1, RowY + 1))).Append(" Attached total ").Append(MoreRooms.PantryFood.Attached.Count).Append('\n');
        }

        private static GameObject NewFood(int cell, float units)
        {
            GameObject food = Spawn(FoodId, cell);
            food.GetComponent<PrimaryElement>().Units = units;
            food.GetComponent<PrimaryElement>().Temperature = 293.15f;
            return food;
        }

        private static GameObject FirstFood(GameObject storageGo) => storageGo?.GetComponent<Storage>().items.FirstOrDefault(x => x != null && Db.Get().Amounts.Rot.Lookup(x) != null);

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.002f;

        private static IEnumerator Pantry(string[] p, StringBuilder o, Report r)
        {
            if (p[1] == "find") { yield return PantryFind(o, r); yield break; }
            if (!PantryOk(r)) yield break;
            switch (p[1])
            {
                case "food":
                {
                    foreach (GameObject s in new[] { F1, F2, RB })
                        if (FirstFood(s) == null) s.GetComponent<Storage>().Store(NewFood(Grid.PosToCell(s), 5f), true);
                    NewFood(C(3), 5f);
                    yield return RunFor(2.5f);
                    FoodState(o);
                    break;
                }
                case "state": FoodState(o); break;
                case "rates":
                {
                    yield return RunFor(1.5f);
                    FoodState(o);
                    GameObject a = FirstFood(F1), b = FirstFood(F2), c = FirstFood(RB);
                    GameObject fl = FoodItems().FirstOrDefault(x => x.Key == "floor").Value;
                    r.Check(a != null && Near(Delta(a), -0.425f) && PantryCount(a) == 1, "F1 (powered fridge in Pantry) -0.425, one Pantry modifier", a == null ? "no food" : K(Delta(a)));
                    r.Check(b != null && Near(Delta(b), -0.425f) && PantryCount(b) == 1, "F2 -0.425", b == null ? "no food" : K(Delta(b)));
                    r.Check(c != null && Near(Delta(c), -0.85f) && PantryCount(c) == 1, "Ration Box (warm) in Pantry -0.85", c == null ? "no food" : K(Delta(c)));
                    r.Check(fl != null && Near(Delta(fl), -1f) && PantryCount(fl) == 0, "loose food on the Pantry floor -1.0, no modifier", fl == null ? "none" : K(Delta(fl)));
                    r.Check(a != null && (Db.Get().Amounts.Rot.Lookup(a).GetTooltip() ?? "").Contains("Pantry"), "rot tooltip has a Pantry line");
                    if (a != null) o.Append("  tooltip F1: ").Append(ToolkitProbe.Ui.StripTags(Db.Get().Amounts.Rot.Lookup(a).GetTooltip()).Replace("\n", " / ")).Append('\n');
                    break;
                }
                case "unpower":
                {
                    var flag = new Operational.Flag("b15_off", Operational.Flag.Type.Requirement);
                    F1.GetComponent<Operational>().SetFlag(flag, false);
                    GameObject a = FirstFood(F1);
                    // The fridge chilled the food below its rot temperature, which counts as refrigerated anywhere: warm it.
                    a.GetComponent<PrimaryElement>().Temperature = 293.15f;
                    yield return RunFor(2f);
                    o.Append("  F1 off (active ").Append(F1.GetComponent<Operational>().IsActive).Append("): ").Append(FoodLine("F1", a)).Append('\n');
                    r.Check(Near(Delta(a), -0.85f) && PantryCount(a) == 1, "unpowered fridge in Pantry -0.85", K(Delta(a)));
                    F1.GetComponent<Operational>().SetFlag(flag, true);
                    yield return RunFor(2f);
                    o.Append("  F1 on: ").Append(FoodLine("F1", a)).Append('\n');
                    r.Check(Near(Delta(a), -0.425f), "back on: -0.425", K(Delta(a)));
                    break;
                }
                case "drop":
                {
                    GameObject b = FirstFood(F2);
                    if (!r.Require(b != null, "food in F2")) break;
                    F2.GetComponent<Storage>().Drop(b);
                    int now = PantryCount(b);
                    yield return Kit.RealSeconds(1f);
                    o.Append("  dropped: same frame pantryMods ").Append(now).Append("; after 1 s (paused=").Append(Kit.Paused).Append(") ").Append(FoodLine("dropped", b)).Append('\n');
                    r.Check(now == 0 && PantryCount(b) == 0 && !MoreRooms.PantryFood.Attached.ContainsKey(b), "dropped stack: modifier gone at once");
                    b.GetComponent<PrimaryElement>().Temperature = 293.15f;
                    yield return RunFor(1.5f);
                    r.Check(Near(Delta(b), -1f), "dropped stack on the floor -1.0", K(Delta(b)));
                    F2.GetComponent<Storage>().Store(b, true);
                    yield return Kit.Frames(2);
                    r.Check(PantryCount(b) == 1, "stored again: one Pantry modifier");
                    break;
                }
                case "take":
                {
                    GameObject a = FirstFood(F1);
                    if (!r.Require(a != null && a.GetComponent<PrimaryElement>().Units > 2.5f, "food in F1 with more than 2.5 units")) break;
                    Pickupable part = a.GetComponent<Pickupable>().Take(2f);
                    yield return Kit.Frames(2);
                    if (!r.Require(part != null, "Take returned a part")) break;
                    tracked.Add(part.gameObject);
                    o.Append("  ").Append(FoodLine("part", part.gameObject)).Append("\n  ").Append(FoodLine("rest", a)).Append('\n');
                    r.Check(part.gameObject != a && PantryCount(part.gameObject) == 0 && PantryCount(a) == 1, "split: the part taken has no Pantry line, the rest keeps one");
                    yield return RunFor(1.5f);
                    r.Check(PantryCount(part.gameObject) == 0 && Near(Delta(a), -0.425f), "after a refresh: part none, rest -0.425", K(Delta(part.gameObject)) + " / " + K(Delta(a)));
                    // Store the part back: it merges into the stored stack (absorbed).
                    F1.GetComponent<Storage>().Store(part.gameObject, true);
                    yield return Kit.Frames(2);
                    o.Append("  part stored back: F1 items ").Append(F1.GetComponent<Storage>().items.Count).Append(" ").Append(FoodLine("F1", FirstFood(F1))).Append('\n');
                    break;
                }
                case "merge":
                {
                    GameObject a = FirstFood(F1);
                    float before = a.GetComponent<PrimaryElement>().Units;
                    GameObject extra = NewFood(Grid.PosToCell(F1), 3f);
                    yield return Kit.Frames(2);
                    GameObject result = F1.GetComponent<Storage>().Store(extra, true);
                    yield return Kit.Frames(2);
                    int items = F1.GetComponent<Storage>().items.Count(x => x != null && x.PrefabID().Name == FoodId);
                    o.Append("  merged: result is stored stack ").Append(result == a).Append(", units ").Append(K(before)).Append(" -> ").Append(K(a.GetComponent<PrimaryElement>().Units)).Append(", Meal Lice stacks in F1 ").Append(items).Append('\n');
                    yield return RunFor(1.5f);
                    o.Append("  ").Append(FoodLine("F1", a)).Append('\n');
                    r.Check(result == a && items == 1 && PantryCount(a) == 1 && Near(Delta(a), -0.425f), "second stack merged: one Pantry line, x0.85 (-0.425)");
                    break;
                }
                case "opt":
                {
                    SetOpt("MoreRoomsPantry", "false", o);
                    float t0 = Time.realtimeSinceStartup;
                    bool[] ok = new bool[1];
                    yield return Kit.Until(() => FoodItems().All(x => PantryCount(x.Value) == 0), 1f, ok);
                    o.Append("  modifiers gone after ").Append(K(Time.realtimeSinceStartup - t0)).Append(" real s: ").Append(ok[0]).Append(" room ").Append(RoomAt(Grid.XYToCell(RowX + 1, RowY + 1))).Append('\n');
                    r.Check(ok[0], "Pantry option off: every modifier gone within 1 s");
                    yield return RunFor(1.5f);
                    FoodState(o);
                    GameObject a = FirstFood(F1), c = FirstFood(RB);
                    r.Check(Near(Delta(a), -0.5f) && Near(Delta(c), -1f), "outside a Pantry: fridge -0.5, Ration Box -1.0", K(Delta(a)) + " / " + K(Delta(c)));
                    SetOpt("MoreRoomsPantry", "true", o);
                    yield return Settle();
                    yield return RunFor(1.5f);
                    r.Check(PantryCount(a) == 1 && Near(Delta(a), -0.425f), "option back on: Pantry again", RoomAt(Grid.XYToCell(RowX + 1, RowY + 1)) + " " + K(Delta(a)));
                    break;
                }
                case "door":
                {
                    int dc = SInt("door");
                    GameObject door = BuildingAt(dc);
                    if (!r.Require(IsDoor(door), "the room's door at " + dc)) break;
                    string defId = door.PrefabID().Name;
                    Orientation orient = door.GetComponent<Rotatable>() != null ? door.GetComponent<Rotatable>().GetOrientation() : Orientation.Neutral;
                    Tag[] mats = door.GetComponent<Deconstructable>().constructionElements;
                    door.GetComponent<Deconstructable>().ForceDestroyAndGetMaterials();
                    float t0 = Time.realtimeSinceStartup, g0 = GameClock.Instance.GetTime();
                    Kit.Unpause();
                    float roomAt = -1f, modsAt = -1f;
                    while (Time.realtimeSinceStartup - t0 < 15f && (roomAt < 0f || modsAt < 0f))
                    {
                        if (roomAt < 0f && RoomAt(Grid.XYToCell(RowX + 1, RowY + 1)) != "GravitasToolkit_Pantry") roomAt = GameClock.Instance.GetTime() - g0;
                        if (modsAt < 0f && FoodItems().All(x => PantryCount(x.Value) == 0)) modsAt = GameClock.Instance.GetTime() - g0;
                        yield return null;
                    }
                    Kit.Pause();
                    o.Append("  door ").Append(defId).Append(" removed: room ").Append(RoomAt(Grid.XYToCell(RowX + 1, RowY + 1))).Append(" after ").Append(K(roomAt)).Append(" game s, modifiers gone after ").Append(K(modsAt)).Append(" game s\n");
                    r.Check(roomAt >= 0f && modsAt >= 0f && modsAt - roomAt <= 1f, "door removed: modifiers gone within 1 s of the room change");
                    FoodState(o);
                    // Rebuild it.
                    BuildingDef def = Assets.GetBuildingDef(defId);
                    GameObject nd = def.Build(dc, orient, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
                    yield return Settle();
                    yield return RunFor(1.5f);
                    o.Append("  door rebuilt: ").Append(nd != null).Append(" room ").Append(RoomAt(Grid.XYToCell(RowX + 1, RowY + 1))).Append('\n');
                    r.Check(RoomAt(Grid.XYToCell(RowX + 1, RowY + 1)) == "GravitasToolkit_Pantry" && PantryCount(FirstFood(F1)) == 1, "door back: Pantry and modifier again");
                    break;
                }
                case "decon":
                {
                    GameObject b = FirstFood(F2);
                    if (!r.Require(b != null, "food in F2")) break;
                    tracked.Add(b);
                    F2.GetComponent<Deconstructable>().ForceDestroyAndGetMaterials();
                    float t0 = Time.realtimeSinceStartup;
                    bool[] ok = new bool[1];
                    yield return Kit.Until(() => b != null && PantryCount(b) == 0 && !MoreRooms.PantryFood.Attached.ContainsKey(b), 1f, ok);
                    yield return Kit.Frames(2);
                    o.Append("  F2 deconstructed: food ").Append(b == null ? "destroyed" : FoodLine("dropped", b)).Append(" after ").Append(K(Time.realtimeSinceStartup - t0)).Append(" real s\n");
                    r.Check(ok[0], "fridge deconstructed with food inside: modifier gone within 1 s");
                    yield return RunFor(1.5f);
                    if (b != null) r.Check(PantryCount(b) == 0 && Near(Delta(b), -1f), "dropped food -1.0", K(Delta(b)));
                    // Rebuild F2 and refill it with the same food.
                    GameObject nf = Kit.SpawnBuilding("Refrigerator", C(1), out string fail);
                    yield return Settle();
                    yield return RunFor(2f);
                    if (nf != null && b != null) { nf.GetComponent<TreeFilterable>()?.UpdateFilters(new HashSet<Tag>()); nf.GetComponent<Storage>().Store(b, true); }
                    yield return RunFor(1.5f);
                    o.Append("  F2 rebuilt: ").Append(nf != null ? "yes" : fail).Append(" powered ").Append(nf != null && nf.GetComponent<Operational>().IsActive).Append(" room ").Append(RoomAt(Grid.XYToCell(RowX + 1, RowY + 1))).Append('\n');
                    FoodState(o);
                    break;
                }
                default: r.Check(false, "known pantry step " + p[1]); break;
            }
        }

        // ================================================================== Gym schedule

        private static Schedule TestSchedule() => ScheduleManager.Instance.GetSchedules().FirstOrDefault(s => s.name == SchedName);

        private static string Hours(Schedule s)
        {
            var sb = new StringBuilder();
            foreach (ScheduleBlock b in s.GetBlocks())
            {
                string g = b.GroupId;
                sb.Append(g == GymSchedule.ExerciseGroup?.Id ? 'E' : g == Db.Get().ScheduleGroups.Worktime.Id ? 'W' : g == Db.Get().ScheduleGroups.Recreation.Id ? 'R'
                    : g == Db.Get().ScheduleGroups.Sleep.Id ? 'S' : g == Db.Get().ScheduleGroups.Hygene.Id ? 'H' : '?');
            }
            return sb.ToString();
        }

        private static List<MinionIdentity> TestDupes()
        {
            Schedule s = TestSchedule();
            if (s == null) return new List<MinionIdentity>();
            return s.GetAssigned().Select(x => x.Get()).Where(x => x != null).Select(x => x.GetComponent<MinionIdentity>()).Where(x => x != null).ToList();
        }

        private static bool Exercising(MinionIdentity m)
        {
            WorkerBase w = m.GetComponent<WorkerBase>();
            foreach (var kv in ExerciseStation.InGym)
                if (kv.Value != null && kv.Value.IsExercising(w, out _)) return true;
            return false;
        }

        private static string DupeLine(MinionIdentity m)
        {
            Chore c = m.GetComponent<ChoreDriver>().GetCurrentChore();
            Schedule s = ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>());
            return m.GetProperName() + " chore " + (c == null ? "none" : c.choreType.Id) + " exercising " + Exercising(m) + " block " + (s == null ? "-" : s.GetCurrentScheduleBlock().GroupId);
        }

        private static IEnumerator Gym(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "setup":
                {
                    if (!r.Require(GymSchedule.Offered(), "Exercise shifts offered", "registered " + GymSchedule.Registered + " gym stations " + ExerciseStation.InGym.Count)) yield break;
                    Schedule s = TestSchedule() ?? ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, SchedName, false);
                    int cur = s.GetCurrentBlockIdx();
                    for (int k = 0; k < 16; k++) s.SetBlockGroup((cur - 1 + k + 24) % 24, GymSchedule.ExerciseGroup);
                    state["hours"] = Hours(s);
                    o.Append("  schedule ").Append(SchedName).Append(" hour ").Append(cur).Append(": ").Append(Hours(s)).Append('\n');
                    // Up to 3 standard Duplicants who can reach a Gym wheel, nearest first.
                    var wheels = ExerciseStation.InGym.Keys.Where(g => g != null).ToList();
                    o.Append("  standard Duplicants per world: ").Append(string.Join(", ", Kit.Dupes().Where(m => Db.Get().Amounts.Calories.Lookup(m) != null).GroupBy(m => m.GetMyWorldId()).Select(g => "w" + g.Key + "=" + g.Count()).ToArray())).Append('\n');
                    o.Append("  Gym wheels: ").Append(string.Join(", ", wheels.Select(g => "w" + g.GetMyWorldId() + "@" + Grid.CellToXY(Grid.PosToCell(g))).ToArray())).Append('\n');
                    var picks = Kit.Dupes().Where(m => Db.Get().Amounts.Calories.Lookup(m) != null)
                        .Select(m => new { m, w = wheels.Where(g => g.GetMyWorldId() == m.GetMyWorldId() && m.GetComponent<Navigator>().CanReach(g.GetComponent<Workable>()))
                            .OrderBy(g => (g.transform.position - m.transform.position).sqrMagnitude).FirstOrDefault() })
                        .Where(x => x.w != null).OrderBy(x => (x.w.transform.position - x.m.transform.position).sqrMagnitude).Take(3).ToList();
                    if (picks.Count == 0 && wheels.Count > 0)
                    {
                        // Nobody reaches the colony's Gym: teleport the three standard Duplicants nearest to it inside, if it has air.
                        ManualGenerator w0 = wheels[0];
                        int wc = Grid.PosToCell(w0);
                        CavityInfo gcav = Game.Instance.roomProber.GetCavityForCell(wc);
                        int oxy = gcav == null ? 0 : gcav.cells.Count(c => Grid.Element[c].id == SimHashes.Oxygen && Grid.Mass[c] > 0.5f);
                        o.Append("  nobody reaches a wheel; Gym cavity ").Append(gcav?.NumCells).Append(" cells, oxygen cells ").Append(oxy).Append(", room ").Append(gcav?.room?.roomType?.Id).Append('\n');
                        if (gcav != null && oxy >= gcav.NumCells / 2)
                        {
                            var near = Kit.Dupes().Where(m => Db.Get().Amounts.Calories.Lookup(m) != null && m.GetMyWorldId() == w0.GetMyWorldId())
                                .OrderBy(m => (m.transform.position - w0.transform.position).sqrMagnitude).Take(3).ToList();
                            for (int i = 0; i < near.Count; i++)
                            {
                                ManualGenerator g = wheels[i % wheels.Count];
                                near[i].GetComponent<Navigator>().Stop();
                                near[i].transform.SetPosition(Grid.CellToPosCBC(Grid.PosToCell(g), Grid.SceneLayer.Move));
                                picks.Add(new { m = near[i], w = g });
                                o.Append("  teleported ").Append(near[i].GetProperName()).Append(" to the wheel at ").Append(Grid.CellToXY(Grid.PosToCell(g))).Append('\n');
                            }
                        }
                    }
                    foreach (var x in picks)
                    {
                        Schedulable sch = x.m.GetComponent<Schedulable>();
                        ScheduleManager.Instance.GetSchedule(sch)?.Unassign(sch);
                        s.Assign(sch);
                        o.Append("  assigned ").Append(x.m.GetProperName()).Append(" (").Append(K((x.w.transform.position - x.m.transform.position).magnitude)).Append(" tiles from a wheel)\n");
                    }
                    r.Check(picks.Count > 0, "Duplicants assigned to the Exercise schedule", picks.Count.ToString());
                    break;
                }
                case "paint":
                {
                    // gym:paint:<24 letters E/W/R/S/H>
                    Schedule s = TestSchedule();
                    var sg = Db.Get().ScheduleGroups;
                    for (int i = 0; i < 24 && i < p[2].Length; i++)
                    {
                        char ch = p[2][i];
                        s.SetBlockGroup(i, ch == 'E' ? GymSchedule.ExerciseGroup : ch == 'W' ? sg.Worktime : ch == 'R' ? sg.Recreation : ch == 'S' ? sg.Sleep : sg.Hygene);
                    }
                    state["hours"] = Hours(s);
                    o.Append("  painted ").Append(Hours(s)).Append('\n');
                    break;
                }
                case "state":
                {
                    Schedule s = TestSchedule();
                    if (!r.Require(s != null, "schedule " + SchedName + " exists")) yield break;
                    string h = Hours(s);
                    o.Append("  hours ").Append(h).Append(" (expected ").Append(state.TryGetValue("hours", out string want) ? want : "?").Append(") current block ").Append(s.GetCurrentBlockIdx()).Append('\n');
                    if (want != null) r.Equal(want, h, "Exercise hours as painted");
                    foreach (MinionIdentity m in TestDupes()) o.Append("  ").Append(DupeLine(m)).Append('\n');
                    o.Append("  GymScheduleData count ").Append(GymScheduleData.Instance == null ? -1 : GymScheduleData.Instance.Count).Append(" swappedForSave ").Append(GymSchedule.swappedForSave.Count).Append('\n');
                    break;
                }
                case "wait":
                {
                    bool[] ok = new bool[1];
                    bool was = Kit.Paused;
                    Kit.Unpause();
                    float g0 = GameClock.Instance.GetTime();
                    yield return Kit.Until(() => TestDupes().Any(Exercising) || GameClock.Instance.GetTime() - g0 > F(p[2]), F(p[2]) + 30f, ok);
                    if (was) Kit.Pause();
                    foreach (MinionIdentity m in TestDupes()) o.Append("  ").Append(DupeLine(m)).Append('\n');
                    r.Check(TestDupes().Any(Exercising), "a test Duplicant is exercising on a Gym wheel", "after " + K(GameClock.Instance.GetTime() - g0) + " game s");
                    break;
                }
                default: r.Check(false, "known gym step " + p[1]); break;
            }
        }

        // ================================================================== Robot booster

        private static RobotBoosterSlot TestSlot()
        {
            int cell = SInt("robotcell");
            RobotBoosterSlot best = null;
            foreach (RobotBoosterSlot s in RobotBoosters.Live)
            {
                if (s == null) continue;
                if (s.installedRef.Get() != null || s.chosen.IsValid) return s;
                if (cell >= 0 && Grid.PosToCell(s) == cell) best = s;
            }
            return best;
        }

        private static string SlotLine(RobotBoosterSlot s)
        {
            if (s == null) return "no slot";
            GameObject inst = s.Installed;
            Pickupable pk = inst == null ? null : inst.GetComponent<Pickupable>();
            AttributeInstance dig = Db.Get().Attributes.Digging.Lookup(s.gameObject);
            return s.gameObject.PrefabID().Name + " @" + Grid.CellToXY(Grid.PosToCell(s)) + " chosen " + (s.chosen.IsValid ? s.chosen.Name : "-") + " installed " + (inst == null ? "-" : inst.PrefabID().Name)
                + " in " + (pk == null || pk.storage == null ? "-" : pk.storage.storageID.IsValid ? pk.storage.storageID.Name : "carry") + " savedItem " + (s.savedItem != null)
                + " digging " + (dig == null ? "-" : K(dig.GetTotalValue())) + " status [" + string.Join(" | ", StatusAll(s.gameObject).Where(x => x.Contains("Booster")).ToArray()) + "]";
        }

        private static IEnumerator Rb(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "setup":
                {
                    if (!r.Require(RobotBoosters.IsActive && RobotBoosters.ContentAvailable, "RobotBoosters active with boosters in this colony", "active " + RobotBoosters.IsActive + " content " + RobotBoosters.ContentAvailable)) yield break;
                    RobotBoosterSlot slot = RobotBoosters.Live.FirstOrDefault(s => s != null && s.Offered && !s.IsDead && s.gameObject.PrefabID().Name != "FetchDrone");
                    o.Append("  robots with a slot: ").Append(string.Join(", ", RobotBoosters.Live.Where(s => s != null).Select(s => s.gameObject.PrefabID().Name + "@w" + s.gameObject.GetMyWorldId()).ToArray())).Append('\n');
                    if (slot == null)
                    {
                        MinionIdentity m = Kit.Dupes().First(x => Db.Get().Amounts.Calories.Lookup(x) != null);
                        GameObject bot = GameUtil.KInstantiate(Assets.GetPrefab(new Tag("MorbRover")), Grid.CellToPosCBC(Grid.PosToCell(m), Grid.SceneLayer.Creatures), Grid.SceneLayer.Creatures);
                        bot.SetActive(true);
                        yield return Kit.Frames(5);
                        slot = bot.GetComponent<RobotBoosterSlot>();
                        o.Append("  spawned a Biobot next to ").Append(m.GetProperName()).Append('\n');
                    }
                    if (!r.Require(slot != null, "a robot slot")) yield break;
                    state["robotcell"] = Grid.PosToCell(slot).ToString(Inv);
                    Tag booster = new Tag(slot.gameObject.PrefabID().Name == "FetchDrone" ? "Booster_Carry1" : "Booster_Dig1");
                    float dig0 = Db.Get().Attributes.Digging.Lookup(slot.gameObject)?.GetTotalValue() ?? -1f;
                    GameObject item = Spawn(booster.Name, Grid.PosToCell(slot));
                    yield return Kit.Frames(2);
                    slot.Choose(booster);
                    yield return Kit.Frames(2);
                    slot.boosterStorage.Store(item, true);
                    yield return RunFor(1f);
                    o.Append("  ").Append(SlotLine(slot)).Append(" (digging before ").Append(K(dig0)).Append(")\n");
                    r.Check(slot.Installed == item, "booster installed (adopted from the booster storage)");
                    break;
                }
                case "state":
                {
                    RobotBoosterSlot slot = TestSlot();
                    o.Append("  ").Append(SlotLine(slot)).Append('\n');
                    r.Check(slot != null && slot.Installed != null && slot.Installed.GetComponent<Pickupable>().storage == slot.boosterStorage && slot.savedItem == null,
                        "booster installed, in the booster storage, no save move left over");
                    break;
                }
                default: r.Check(false, "known rb step " + p[1]); break;
            }
        }

        // ================================================================== saves

        private static string Leftovers()
        {
            RobotBoosterSlot slot = TestSlot();
            int workBlocks = 0;
            Schedule s = TestSchedule();
            if (s != null) workBlocks = Hours(s).Count(c => c == 'W');
            return "swappedForSave " + GymSchedule.swappedForSave.Count + " savedSlots " + RobotBoosters.savedSlots.Count + " test schedule " + (s == null ? "-" : Hours(s))
                + " W-hours " + workBlocks + " slot " + (slot == null ? "-" : "savedItem " + (slot.savedItem != null) + " boosterStorage " + slot.boosterStorage.items.Count + " carry " + (slot.carryStorage == null ? -1 : slot.carryStorage.items.Count));
        }

        private static void Save(string name, StringBuilder o, Report r)
        {
            string path = SaveDir + name + ".sav";
            string[] protectedNames = { "ToolkitTest", "Batch4Tubes", "B5_E1_SO", "B5_D1_Scenarios" };
            if (!r.Require(!protectedNames.Contains(name), "not a protected test save")) return;
            float t0 = Time.realtimeSinceStartup;
            SaveLoader.Instance.Save(path, false, false);
            o.Append("  saved ").Append(path).Append(" in ").Append(K(Time.realtimeSinceStartup - t0)).Append(" s, size ").Append(File.Exists(path) ? new FileInfo(path).Length : -1).Append('\n');
            o.Append("  right after: ").Append(Leftovers()).Append(" GymScheduleData ").Append(GymScheduleData.Instance?.Count).Append('\n');
            r.Check(GymSchedule.swappedForSave.Count == 0 && RobotBoosters.savedSlots.Count == 0, "no swap or booster move left after the save");
        }

        private static IEnumerator Auto(string name, StringBuilder o, Report r)
        {
            string path = SaveDir + name + ".sav";
            if (File.Exists(path)) File.Delete(path);
            List<MinionIdentity> dupes = TestDupes();
            var before = dupes.ToDictionary(m => m, m => DupeLine(m));
            foreach (var kv in before) o.Append("  before: ").Append(kv.Value).Append('\n');
            Kit.Unpause();
            yield return Kit.Frames(3);
            int swappedFrames = 0, frames = 0, choreChanges = 0, workChores = 0, swapUnpausedFrames = 0;
            float swapGameStart = -1f, swapGameEnd = -1f;
            var lastChore = dupes.ToDictionary(m => m, m => m.GetComponent<ChoreDriver>().GetCurrentChore());
            Game.Instance.StartDelayedSave(path, true, false);
            float t0 = Time.realtimeSinceStartup;
            long lastLen = -1; float stableSince = -1f;
            while (Time.realtimeSinceStartup - t0 < 60f)
            {
                frames++;
                Schedule s = TestSchedule();
                if (s != null && s.GetBlocks().Any(b => b.GroupId == Db.Get().ScheduleGroups.Worktime.Id) && Hours(s).Count(c => c == 'W') > state.GetValueSafe("hours")?.Count(c => c == 'W'))
                {
                    swappedFrames++;
                    float gt = GameClock.Instance.GetTime();
                    if (swapGameStart < 0f) swapGameStart = gt;
                    swapGameEnd = gt;
                    if (Time.timeScale > 0f) swapUnpausedFrames++;
                }
                foreach (MinionIdentity m in dupes)
                {
                    Chore c = m.GetComponent<ChoreDriver>().GetCurrentChore();
                    if (c != lastChore[m])
                    {
                        choreChanges++;
                        o.Append("  frame ").Append(frames).Append(' ').Append(m.GetProperName()).Append(" chore -> ").Append(c == null ? "none" : c.choreType.Id).Append('\n');
                        if (c != null && c.choreType.groups.Any(g => g.Id != "Recreation") && c.choreType.Id != "GravitasToolkit_Exercise") workChores++;
                        lastChore[m] = c;
                    }
                }
                if (File.Exists(path))
                {
                    long len = new FileInfo(path).Length;
                    if (len != lastLen) { lastLen = len; stableSince = Time.realtimeSinceStartup; }
                    else if (len > 0 && Time.realtimeSinceStartup - stableSince > 2f && GymSchedule.swappedForSave.Count == 0) break;
                }
                yield return null;
            }
            yield return Kit.RealSeconds(2f);
            o.Append("  autosave ").Append(File.Exists(path) ? "written, " + new FileInfo(path).Length + " bytes" : "NOT written").Append(" after ").Append(K(Time.realtimeSinceStartup - t0)).Append(" real s; frames ").Append(frames)
                .Append(", frames with Exercise hours reading Work ").Append(swappedFrames).Append(" (game time advanced ").Append(K(swapGameEnd - swapGameStart)).Append(" s over them, timeScale>0 in ")
                .Append(swapUnpausedFrames).Append(" of them), chore changes ").Append(choreChanges).Append('\n');
            foreach (MinionIdentity m in dupes) o.Append("  after: ").Append(DupeLine(m)).Append('\n');
            o.Append("  ").Append(Leftovers()).Append('\n');
            Kit.Pause();
            r.Check(File.Exists(path), "autosave written");
            r.Check(swappedFrames == 0 || swapGameEnd - swapGameStart < 0.001f, "game time did not advance while Exercise hours read as Work", swappedFrames + " frames, " + K(swapGameEnd - swapGameStart) + " game s");
            r.Check(before.Keys.Where(m => before[m].Contains("exercising True")).All(Exercising), "a Duplicant exercising before the autosave still is after");
            r.Check(GymSchedule.swappedForSave.Count == 0 && RobotBoosters.savedSlots.Count == 0, "no swap or booster move left after the autosave");
        }

        private static string GetValueSafe(this Dictionary<string, string> d, string k) => d.TryGetValue(k, out string v) ? v : null;

        private static void FailSave(StringBuilder o, Report r)
        {
            // A save that runs PrepSaveFile and then fails before Game.Save: the prefixes run, the finalizers do not.
            SaveLoader.Instance.PrepSaveFile();
            o.Append("  after PrepSaveFile alone: ").Append(Leftovers()).Append('\n');
            r.Check(GymSchedule.swappedForSave.Count > 0 || RobotBoosters.savedSlots.Count > 0, "the bracket is open (swap and/or booster move in place)");
        }
    }
}
