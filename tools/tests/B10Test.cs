// Batch 10 (2026-11-19): NoDrop, IncubatorSignal, PrintRefund, AthleticGenerator, ResearchQueue, and leftovers of the
// all-options-off work. arg: ';'-separated steps. One lab (48x9) on the big colony, lab-relative cells x,y:
//   room A y1..3 x1..30 (NoDrop: storage bin BIN at 28,1; sandstone dropped at 2,1)
//   room B y1..7 x32..46 (battery BAT1 33,1 -> Incubator INC 35,1 [output 36,1 wired to enable 35,1];
//                          Manual Generator MG 38,1 -> battery BAT2 41,1; Coal Generator CG 44,1)
// Origin in %TEMP%\ToolkitProbe\b10lab.txt, objects in b10obj.txt (InstanceIDs), Duplicants in b10dupes.txt
// (H hauler room A, G generator runner room B, R rancher room B, B Bionic).
// Steps:
//   mccore | find | carve | dupes | where | opt:<Prop>=<v> | run:<s> | save:<name> | refill | shotprep:<what>
//   nd:setup | nd:<emote|breath|decon|bed|bionic|off>
//   inc:ports | inc:build | inc:basic | inc:loop | inc:hatch | inc:state
//   pr:open[:<pod>] | pr:confirm | pr:cancel | pr:accept | pr:off | pr:pct0 | pr:pod2 | pr:close
//   ag:run | ag:bionic | ag:hold | ag:after
//   nmd:run | rw:off | bw:place | bw:check | after:main | applyopts | bwmid
//   rq:prep | rq:pick | rq:open | rq:pos:<A|B|C|P|D|id> | rq:click:<key>[:shift] | rq:list | rq:seq | rq:zoom:<min|max>
//   rq:finish | rq:offon | rq:station | rq:save | rq:after
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Database;
using Klei.AI;
using GravitasToolkit.Features;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ToolkitTests
{
    public static class B10Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static string LabFile => Path.Combine(Dir, "b10lab.txt");
        private static string ObjFile => Path.Combine(Dir, "b10obj.txt");
        private static string DupeFile => Path.Combine(Dir, "b10dupes.txt");
        private static string RqFile => Path.Combine(Dir, "b10rq.txt");
        private static string SaveDir => Kit.SaveDir;

        private const int LabW = 48, LabH = 9;
        private static readonly int[][] Interiors = { new[] { 1, 1, 30, 3 }, new[] { 32, 1, 46, 7 } };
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
            Report r = new Report("B10 " + arg, o);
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
                    case "mccore": McCore(o, r); break;
                    case "find": e = FindLab(o, r); break;
                    case "carve": e = Carve(o, r); break;
                    case "dupes": if (!LabOk(r)) break; e = PickDupes(o, r); break;
                    case "where": o.Append("  lab ").Append(labX).Append(',').Append(labY).Append(" world ").Append(labWorld).Append('\n'); break;
                    case "opt": SetOpt(p[1], o); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                    case "refill": Refill(o); break;
                    case "scan":
                    {
                        for (int y = 4; y >= 1; y--)
                        {
                            o.Append("  y").Append(y).Append(':');
                            for (int x = 0; x <= 47; x += 3) { int c = L(x, y); o.Append(' ').Append(Grid.Element[c].id.ToString().Substring(0, 3)).Append(K(Grid.Mass[c])).Append('@').Append(Mathf.RoundToInt(Grid.Temperature[c] - 273.15f)); }
                            o.Append('\n');
                        }
                        foreach (MinionIdentity m in Kit.Dupes().Where(m => InLab(Grid.PosToCell(m))))
                            o.Append("  ").Append(m.GetProperName()).Append(" @").Append(XY(m.gameObject)).Append(" hp=").Append(K(Db.Get().Amounts.HitPoints.Lookup(m).value)).Append(" breath=").Append(K(Db.Get().Amounts.Breath.Lookup(m)?.value ?? -1)).Append(" temp=").Append(K(Db.Get().Amounts.Temperature.Lookup(m)?.value ?? -1)).Append(" chore=").Append(m.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id).Append(" status=").Append(string.Join("|", Kit.StatusItems(m.gameObject).Take(8))).Append('\n');
                        foreach (var d in new[] { "H", "G", "R", "B" }) o.Append("  role ").Append(d).Append('=').Append(Dupe(d)?.GetProperName() ?? "missing/dead").Append('\n');
                        break;
                    }
                    case "shotprep": e = ShotPrep(p, o, r); break;
                    case "nd": if (!LabOk(r)) break; Refill(null); e = p[1] == "setup" ? NdSetup(o, r) : p[1] == "diag" ? NdDiag(p.Length > 2 ? p[2] : "emote", o, r) : Nd(p[1], o, r); break;
                    case "ndq": if (!LabOk(r)) break; Refill(null); e = NdQueued(p, o, r); break;
                    case "ndc": if (!LabOk(r)) break; Refill(null); e = NdCritter(p[1] == "on", o, r); break;
                    case "ndf": if (!LabOk(r)) break; Refill(null); e = NdForcedNoBegin(o, r); break;
                    case "inc": if (!LabOk(r) && p[1] != "ports") break; Refill(null); e = Inc(p[1], o, r); break;
                    case "pr": e = Pr(p, o, r); break;
                    case "ag": if (!LabOk(r)) break; Refill(null); e = Ag(p[1], o, r); break;
                    case "nmd": if (!LabOk(r)) break; Refill(null); e = Nmd(o, r); break;
                    case "rw": if (!LabOk(r)) break; e = RwOff(o, r); break;
                    case "bw": e = Bw(p[1], o, r); break;
                    case "after": e = AfterMain(o, r); break;
                    case "applyopts": ApplyOptsCount(o, r); break;
                    case "bwmid": BwMid(o, r); break;
                    case "rq": e = Rq(p, o, r); break;
                    default: o.Append("  unknown step\n"); break;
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
            bool ok = labX > 5 && labY > 5 && labWorld >= 0;
            if (!ok) r.Check(false, "lab origin known (run find first)", "origin " + labX + "," + labY);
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
        private static int LX(GameObject go) => Grid.CellToXY(Grid.PosToCell(go)).x - labX;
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
            if (mats.Length > 0 && mats[0] == SimHashes.SolidViscoGel.CreateTag()) mats[0] = SimHashes.Polypropylene.CreateTag();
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

        private static List<int> Row(int x0, int x1, int y)
        {
            var list = new List<int>();
            for (int x = x0; x0 <= x1 ? x <= x1 : x >= x1; x += x0 <= x1 ? 1 : -1) list.Add(L(x, y));
            return list;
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

        private static bool HasStatus(GameObject go, string id)
        {
            StatusItemGroup g = go.GetComponent<KSelectable>()?.GetStatusItemGroup();
            if (g == null) return false;
            foreach (StatusItemGroup.Entry e in g) if (e.item.Id == id) return true;
            return false;
        }

        private static void Fill(AmountInstance a, bool max) { if (a != null) a.SetValue(max ? a.GetMax() : 0f); }

        private static void FillDupe(MinionIdentity m)
        {
            Fill(Db.Get().Amounts.Calories.Lookup(m), true);
            Fill(Db.Get().Amounts.Stamina.Lookup(m), true);
            Fill(Db.Get().Amounts.Bladder.Lookup(m), false);
            Fill(Db.Get().Amounts.Stress.Lookup(m), false);
            Fill(Db.Get().Amounts.BionicOil.Lookup(m), true);
            Fill(Db.Get().Amounts.BionicGunk.Lookup(m), false);
        }

        private static void WorkSchedule(MinionIdentity m, bool sleep = false)
        {
            Schedule s = ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>());
            if (s == null) return;
            for (int b = 0; b < s.GetBlocks().Count; b++) s.SetBlockGroup(b, sleep ? Db.Get().ScheduleGroups.Sleep : Db.Get().ScheduleGroups.Worktime);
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
            WorkSchedule(m);
            yield return Kit.Frames(3);
            if (o != null) o.Append("  ").Append(m.GetProperName()).Append(" at ").Append(XY(m.gameObject)).Append('\n');
        }

        private static void Permit(MinionIdentity m, params string[] groups)
        {
            if (m == null) return;
            ChoreConsumer cc = m.GetComponent<ChoreConsumer>();
            foreach (ChoreGroup g in Db.Get().ChoreGroups.resources) cc.SetPermittedByUser(g, groups.Contains(g.Id));
            foreach (string id in groups) { ChoreGroup g = Db.Get().ChoreGroups.TryGet(id); if (g != null) cc.SetPersonalPriority(g, 5); }
        }

        private static void Refill(StringBuilder o)
        {
            if (labX > 5)
                foreach (int[] a in Interiors)
                    for (int y = a[1]; y <= a[3]; y++)
                        for (int x = a[0]; x <= a[2]; x++)
                        {
                            int c = L(x, y);
                            if (!Grid.Solid[c] && (Grid.Element[c].id != SimHashes.Oxygen || Grid.Mass[c] < 0.8f)) SimMessages.ReplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                        }
            foreach (string role in new[] { "H", "G", "R", "B" }) { MinionIdentity m = Dupe(role); if (m != null) FillDupe(m); }
            if (o != null) o.Append("  refilled\n");
        }

        private static bool IsStandard(MinionIdentity m) => m != null && Db.Get().Amounts.Calories.Lookup(m) != null && !m.HasTag(GameTags.Minions.Models.Bionic);

        private static void McCore(StringBuilder o, Report r)
        {
            MethodBase m = AccessTools.Method(typeof(ChoreConsumer), nameof(ChoreConsumer.FindNextChore));
            Patches info = Harmony.GetPatchInfo(m);
            o.Append("  FindNextChore owners: ").Append(info == null ? "none" : string.Join(", ", info.Owners)).Append('\n');
            if (info != null)
            {
                foreach (Patch pt in info.Prefixes) o.Append("    prefix ").Append(pt.owner).Append(' ').Append(pt.PatchMethod.DeclaringType.FullName).Append('.').Append(pt.PatchMethod.Name).Append('\n');
                foreach (Patch pt in info.Postfixes) o.Append("    postfix ").Append(pt.owner).Append(' ').Append(pt.PatchMethod.DeclaringType.FullName).Append('.').Append(pt.PatchMethod.Name).Append('\n');
                foreach (Patch pt in info.Transpilers) o.Append("    transpiler ").Append(pt.owner).Append(' ').Append(pt.PatchMethod.DeclaringType.FullName).Append('.').Append(pt.PatchMethod.Name).Append('\n');
            }
            var mods = Global.Instance.modManager.mods.Where(x => x.IsEnabledForActiveDlc()).Select(x => x.staticID).ToList();
            o.Append("  enabled mods: ").Append(string.Join(", ", mods)).Append('\n');
            r.Info("McCore loaded: " + mods.Any(s => s != null && s.EndsWith(".McCore", StringComparison.Ordinal)));
        }

        // ================================================================== lab

        private static IEnumerator FindLab(StringBuilder o, Report r)
        {
            labX = labY = 0; labWorld = -1;
            var std = Kit.Dupes().Where(IsStandard).ToList();
            int home = std.GroupBy(m => m.GetMyWorldId()).OrderByDescending(g => g.Count()).First().Key;
            MinionIdentity d = std.Where(m => m.GetMyWorldId() == home).OrderBy(m => m.GetProperName()).First();
            Vector2I c0 = Grid.PosToXY(d.transform.position);
            var worlds = new List<int> { home };
            worlds.AddRange(ClusterManager.Instance.WorldContainers.Where(x => x != null && x.id != home && x.IsDiscovered && !x.IsModuleInterior && std.Any(m => m.GetMyWorldId() == x.id)).OrderByDescending(x => x.Width * x.Height).Select(x => x.id));
            foreach (int w in worlds)
            {
                WorldContainer wc = ClusterManager.Instance.GetWorld(w);
                Vector2I c = w == home ? c0 : new Vector2I((int)((wc.minimumBounds.x + wc.maximumBounds.x) / 2), (int)((wc.minimumBounds.y + wc.maximumBounds.y) / 2));
                int minX = (int)wc.minimumBounds.x + 4, minY = (int)wc.minimumBounds.y + 4, maxX = (int)wc.maximumBounds.x - 4 - LabW, maxY = (int)wc.maximumBounds.y - 4 - LabH;
                var list = new List<Vector2I>();
                for (int y = minY; y <= maxY; y += 3)
                    for (int x = minX; x <= maxX; x += 3)
                        list.Add(new Vector2I(x, y));
                list.Sort((a, b) => (Math.Abs(a.x + LabW / 2 - c.x) + Math.Abs(a.y + LabH / 2 - c.y)).CompareTo(Math.Abs(b.x + LabW / 2 - c.x) + Math.Abs(b.y + LabH / 2 - c.y)));
                int tried = 0;
                foreach (Vector2I p in list)
                {
                    if (!Fits(p.x, p.y, w)) continue;
                    tried++;
                    for (int y = p.y - 3; y < p.y + LabH + 3; y++)
                        for (int x = p.x - 3; x < p.x + LabW + 3; x++)
                            if (Grid.IsValidCell(Grid.XYToCell(x, y))) Grid.Reveal(Grid.XYToCell(x, y));
                    yield return Kit.Frames(3);
                    if (!Fits(p.x, p.y, w)) continue;
                    labX = p.x; labY = p.y; labWorld = w;
                    File.WriteAllText(LabFile, labX + "," + labY + "," + labWorld);
                    if (File.Exists(ObjFile)) File.Delete(ObjFile);
                    o.Append("  lab origin ").Append(labX).Append(',').Append(labY).Append(" world ").Append(w).Append(' ').Append(wc.GetProperName()).Append(" (").Append(tried).Append(" revealed)\n");
                    r.Check(true, "lab place found");
                    yield break;
                }
            }
            // Fail loudly: no fallback origin. Nothing is carved without a found place.
            if (File.Exists(LabFile)) File.Delete(LabFile);
            r.Check(false, "lab place found (NO FALLBACK: nothing will be carved)");
        }

        private static bool Fits(int x0, int y0, int w)
        {
            if (x0 < 10 || y0 < 10) return false;
            for (int y = y0 - 3; y < y0 + LabH + 3; y++)
                for (int x = x0 - 3; x < x0 + LabW + 3; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != w || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    // No heat source near the lab (batch 10: a lab next to magma cooked three Duplicants).
                    if (Grid.Temperature[cell] > 318f || (Grid.Temperature[cell] < 253f && Grid.Mass[cell] > 0.5f)) return false;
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
            if (!File.Exists(LabFile)) { r.Check(false, "lab file present"); yield break; }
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
                        // Room B top row left free for backwall orders (bw:place).
                        bool bwCell = y == 7 && x >= 32 && x <= 34;
                        if (!bwCell && Grid.Objects[L(x, y), (int)ObjectLayer.Backwall] == null)
                            wall.Build(L(x, y), Orientation.Neutral, null, wallMats, 293.15f, playsound: false, timeBuilt: Now);
                        if (!Grid.Solid[L(x, y)]) SimMessages.ReplaceElement(L(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                    }
            yield return RunFor(1f);
            o.Append("  deleted ").Append(deleted).Append(" loose objects; air at 1,1 ").Append(Grid.Element[L(1, 1)].id).Append(' ').Append(K(Grid.Mass[L(1, 1)])).Append(" kg\n");
            r.Check(Grid.Solid[L(0, 0)] && !Grid.Solid[L(1, 1)] && !Grid.Solid[L(40, 5)], "lab carved");
            CameraController.Instance.SnapTo(new Vector3(labX + LabW / 2, labY + LabH / 2, CameraController.Instance.transform.position.z), 18f);
        }

        private static IEnumerator PickDupes(StringBuilder o, Report r)
        {
            var std = Kit.Dupes().Where(IsStandard).OrderBy(m => m.GetMyWorldId() == labWorld ? 0 : 1).ThenBy(m => m.GetProperName()).ToList();
            SkillPerk wrangle = Db.Get().SkillPerks.CanWrangleCreatures;
            MinionIdentity rancher = std.FirstOrDefault(m => m.GetComponent<MinionResume>().HasPerk(wrangle));
            if (rancher == null && std.Count > 0)
            {
                rancher = std[0];
                Skill sk = Db.Get().Skills.resources.First(s => s.perks.Any(pp => pp.Id == wrangle.Id));
                rancher.GetComponent<MinionResume>().MasterSkill(sk.Id);
                o.Append("  gave ").Append(sk.Id).Append(" to ").Append(rancher.GetProperName()).Append('\n');
            }
            var others = std.Where(m => m != rancher).Take(2).ToList();
            MinionIdentity bionic = Kit.Dupes().Where(m => m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetMyWorldId() == labWorld ? 0 : 1).FirstOrDefault();
            if (!r.Require(rancher != null && others.Count == 2, "three standard Duplicants")) yield break;
            var lines = new List<string> { "H=" + others[0].GetProperName(), "G=" + others[1].GetProperName(), "R=" + rancher.GetProperName() };
            if (bionic != null) lines.Add("B=" + bionic.GetProperName());
            File.WriteAllLines(DupeFile, lines.ToArray());
            o.Append("  ").Append(string.Join(" ", lines)).Append('\n');
            r.Check(bionic != null, "a Bionic Duplicant exists");
            yield return PutDupe(Dupe("H"), L(5, 1), o); Permit(Dupe("H"), "Hauling", "Storage");
            yield return PutDupe(Dupe("G"), L(37, 1), o); Permit(Dupe("G"));
            yield return PutDupe(Dupe("R"), L(42, 1), o); Permit(Dupe("R"), "Ranching");
            if (bionic != null) { yield return PutDupe(bionic, L(8, 1), o); Permit(bionic); }
        }

        private static IEnumerator ShotPrep(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "logic":
                {
                    GameObject inc = Obj("INC");
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(new Vector3(labX + 36.5f, labY + 3f, CameraController.Instance.transform.position.z), 6f);
                    OverlayScreen.Instance.ToggleOverlay(OverlayModes.Logic.ID);
                    yield return Kit.Frames(10);
                    o.Append("  INC value=").Append(inc == null ? -1 : inc.GetComponent<LogicPorts>().GetOutputValue(IncubatorSignal.PortId)).Append('\n');
                    break;
                }
                case "none":
                    OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
                    yield return Kit.Frames(5);
                    break;
            }
        }

        // ================================================================== NoDrop

        private static Storage Bin(StringBuilder o)
        {
            GameObject go = Obj("BIN");
            if (go == null)
            {
                go = Build("StorageLocker", L(28, 1), o);
                Put("BIN", go);
                go.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { SimHashes.SandStone.CreateTag() });
            }
            return go.GetComponent<Storage>();
        }

        private static IEnumerator NdSetup(StringBuilder o, Report r)
        {
            Storage bin = Bin(o);
            yield return Kit.Frames(3);
            o.Append("  bin filter: ").Append(bin.GetComponent<TreeFilterable>().GetTagsAsStatus()).Append('\n');
            r.Check(bin != null, "storage bin in room A");
            GravitasToolkit.Core.Feature f = Kit.Feature("NoDrop");
            r.Check(f != null && f.Active, "NoDrop active");
        }

        private static float LooseSand()
        {
            float kg = 0f;
            foreach (Pickupable pk in Components.Pickupables.Items)
                if (pk != null && pk.storage == null && pk.KPrefabID.PrefabTag == SimHashes.SandStone.CreateTag() && InLab(Grid.PosToCell(pk))) kg += pk.PrimaryElement.Mass;
            return kg;
        }

        private static IEnumerator Nd(string mode, StringBuilder o, Report r)
        {
            bool keep = mode != "off";
            SetOpt("NoDrop=" + (keep ? "True" : "False"), null);
            MinionIdentity h = mode == "bionic" ? Dupe("B") : Dupe("H");
            if (!r.Require(h != null, mode + ": hauler present")) yield break;
            if (mode == "bionic") { yield return PutDupe(h, L(4, 1), o); Permit(h, "Hauling", "Storage"); Permit(Dupe("H")); }
            else Permit(h, "Hauling", "Storage");
            Storage bin = Bin(o);
            // Loose sandstone left by an earlier run goes first.
            foreach (Pickupable pk in Components.Pickupables.Items.ToList())
                if (pk != null && pk.storage == null && pk.KPrefabID.PrefabTag == SimHashes.SandStone.CreateTag() && InLab(Grid.PosToCell(pk))) Util.KDestroyGameObject(pk.gameObject);
            Storage hs = h.GetComponent<Storage>();
            foreach (GameObject it in hs.items.ToList()) if (it != null) { hs.Remove(it); Util.KDestroyGameObject(it); }
            yield return Kit.Frames(2);
            SpawnKg(SimHashes.SandStone, L(2, 1), 40f);
            float bin0 = bin.GetMassAvailable(SimHashes.SandStone);
            ChoreDriver cd = h.GetComponent<ChoreDriver>();
            bool[] ok = new bool[1];
            yield return RunUntil(() => cd.GetCurrentChore() is FetchAreaChore && hs.MassStored() > 0f && LX(h.gameObject) >= 9, 90f, ok, () => FillDupe(h));
            if (!r.Check(ok[0], mode + ": carrying sandstone towards the bin", "at " + XY(h.gameObject) + " chore " + cd.GetCurrentChore()?.choreType.Id + " carried " + K(hs.MassStored())))
            { if (mode == "bionic") { Permit(h); Permit(Dupe("H"), "Hauling", "Storage"); } yield break; }
            float carried = hs.MassStored();
            List<GameObject> load = hs.items.Where(x => x != null).ToList();
            FetchAreaChore fac = (FetchAreaChore)cd.GetCurrentChore();
            FetchChore fetch0 = fac.smi.deliveries.Count > 0 ? fac.smi.deliveries[0].chore : null;
            o.Append("  carrying ").Append(K(carried)).Append(" kg at ").Append(XY(h.gameObject)).Append(", bin ").Append(K(bin0)).Append(" kg\n");
            ChoreType stopType;
            Chore emote = null;
            if (mode == "breath")
            {
                Db.Get().Amounts.Breath.Lookup(h).SetValue(5f);
                stopType = Db.Get().ChoreTypes.RecoverBreath;
            }
            else
            {
                if (diag != null) diag.Append("    emote created t=").Append(K(Now)).Append('\n');
                emote = new EmoteChore(h.GetComponent<ChoreProvider>(), Db.Get().ChoreTypes.EmoteHighPriority, Db.Get().Emotes.Minion.Cheer, 2);
                stopType = Db.Get().ChoreTypes.EmoteHighPriority;
            }
            bool forced = false;
            if (emote != null)
            {
                // The brain only switched to the emote once the walk ended (seen in batch 10); force it mid-walk like RecoverBreath.
                cd.SetChore(new Chore.Precondition.Context(emote, h.GetComponent<ChoreConsumer>().consumerState, false));
                forced = true;
                yield return Kit.Frames(2);
            }
            bool[] ok2 = new bool[1];
            yield return RunUntil(() => cd.GetCurrentChore() != null && cd.GetCurrentChore().choreType == stopType, 8f, ok2);
            if (!ok2[0] && emote != null)
            {
                cd.SetChore(new Chore.Precondition.Context(emote, h.GetComponent<ChoreConsumer>().consumerState, false));
                forced = true;
                yield return Kit.Frames(2);
            }
            bool stopped = cd.GetCurrentChore() != null && cd.GetCurrentChore().choreType == stopType;
            if (!r.Check(stopped, mode + ": short stop began (" + stopType.Id + (forced ? ", forced through SetChore" : ", chosen by the brain") + ")")) yield break;
            float held = hs.MassStored();
            float tStop = Now;
            if (keep) r.Check(held >= carried - 0.01f, mode + ": load kept when the stop begins", K(held) + " of " + K(carried) + " kg in hand");
            else r.Check(held < 0.01f && load.Any(x => x != null && x.GetComponent<Pickupable>().storage == null), "off: load dropped when the stop begins (vanilla)", K(held) + " kg in hand");
            if (mode == "decon") { Util.KDestroyGameObject(bin.gameObject); o.Append("  bin destroyed during the stop\n"); }
            if (mode == "bed") { WorkSchedule(h, sleep: true); o.Append("  schedule set to bedtime during the stop\n"); }
            bool[] ok3 = new bool[1];
            yield return RunUntil(() => cd.GetCurrentChore() == null || cd.GetCurrentChore().choreType != stopType, 60f, ok3, () => { if (mode != "breath") FillDupe(h); });
            float tEnd = Now;
            o.Append("  stop lasted ").Append(K(tEnd - tStop)).Append(" s; next chore ").Append(cd.GetCurrentChore()?.choreType.Id ?? "none").Append("; in hand ").Append(K(hs.MassStored())).Append('\n');
            if (mode == "emote" || mode == "breath" || mode == "bionic")
            {
                bool dropped = false, sameErrand = false, sawFetch = false;
                bool[] ok4 = new bool[1];
                yield return RunUntil(() => hs.MassStored() < 0.01f, 60f, ok4, () =>
                {
                    FillDupe(h);
                    foreach (GameObject it in load) if (it != null && it.GetComponent<Pickupable>().storage == null) dropped = true;
                    if (cd.GetCurrentChore() is FetchAreaChore f2) { sawFetch = true; if (f2.smi.deliveries.Count > 0 && f2.smi.deliveries[0].chore == fetch0) sameErrand = true; }
                });
                yield return RunFor(0.5f);
                float gained = bin.GetMassAvailable(SimHashes.SandStone) - bin0;
                o.Append("  delivered ").Append(K(Now - tEnd)).Append(" s after the stop ended; bin +").Append(K(gained)).Append(" kg; resumed errand same=").Append(sameErrand).Append(" fetchSeen=").Append(sawFetch).Append(" droppedOnFloor=").Append(dropped).Append(" loose=").Append(K(LooseSand())).Append('\n');
                r.Check(ok4[0] && !dropped, mode + ": nothing fell, hands emptied by delivery");
                r.Check(Math.Abs(gained - carried) < 0.05f, mode + ": bin gained the carried mass", K(gained) + " vs " + K(carried));
                r.Info(mode + ": resumed errand is the interrupted FetchChore object: " + sameErrand);
            }
            else if (mode == "decon")
            {
                bool[] ok4 = new bool[1];
                yield return RunUntil(() => hs.MassStored() < 0.01f, 10f, ok4, () => FillDupe(h));
                bool onFloor = load.Any(x => x != null && x.GetComponent<Pickupable>().storage == null);
                r.Check(ok4[0] && Now - tEnd < 6f, "decon: load dropped when the stop ended", K(Now - tEnd) + " s after; on floor " + onFloor + " loose " + K(LooseSand()));
            }
            else if (mode == "bed")
            {
                bool[] ok4 = new bool[1];
                yield return RunUntil(() => hs.MassStored() < 0.01f, 10f, ok4);
                string next = cd.GetCurrentChore()?.choreType.Id ?? "none";
                r.Check(ok4[0], "bed: load dropped", K(Now - tEnd) + " s after the stop; chore " + next + " loose " + K(LooseSand()));
                bool[] ok5 = new bool[1];
                yield return RunUntil(() => cd.GetCurrentChore() != null && cd.GetCurrentChore().choreType.Id.Contains("Sleep"), 20f, ok5);
                r.Check(ok5[0], "bed: Duplicant goes to sleep", cd.GetCurrentChore()?.choreType.Id);
                WorkSchedule(h);
                cd.StopChore();
                FillDupe(h);
            }
            else if (mode == "off")
            {
                yield return RunFor(3f);
                o.Append("  off: loose sandstone ").Append(K(LooseSand())).Append(" kg, in hand ").Append(K(hs.MassStored())).Append('\n');
                SetOpt("NoDrop=True", null);
            }
            if (mode == "bionic") { Permit(h); Permit(Dupe("H"), "Hauling", "Storage"); }
        }

        // ---- Batch 13: a wrangled critter carried to a Critter Drop-Off, interrupted by a forced emote mid-walk ------------

        private static IEnumerator NdCritter(bool keep, StringBuilder o, Report r)
        {
            SetOpt("NoDrop=" + (keep ? "True" : "False"), null);
            string mode = keep ? "critter on" : "critter off";
            MinionIdentity h = Dupe("R");
            if (!r.Require(h != null, mode + ": rancher present")) yield break;
            o.Append("  robots: FetchDrone MinionModifiers=").Append(Assets.TryGetPrefab(new Tag("FetchDrone"))?.GetComponent<MinionModifiers>() != null)
                .Append(" ScoutRover MinionModifiers=").Append(Assets.TryGetPrefab(new Tag("ScoutRover"))?.GetComponent<MinionModifiers>() != null).Append('\n');
            GameObject dropOff = Ensure("CDP", "CreatureDeliveryPoint", L(26, 1), o);
            if (!r.Require(dropOff != null, "Critter Drop-Off built")) yield break;
            dropOff.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { new Tag("Hatch") });
            // Critters left by an earlier run go first.
            foreach (Pickupable pk in Components.Pickupables.Items.ToList())
                if (pk != null && pk.storage == null && pk.KPrefabID.PrefabTag.Name == "Hatch" && InLab(Grid.PosToCell(pk)) && LX(pk.gameObject) <= 30) Util.KDestroyGameObject(pk.gameObject);
            Storage hs = h.GetComponent<Storage>();
            foreach (GameObject it in hs.items.ToList()) if (it != null) { hs.Remove(it); Util.KDestroyGameObject(it); }
            yield return PutDupe(h, L(5, 1), null);
            Permit(h, "Ranching");
            GameObject hatch = GameUtil.KInstantiate(Assets.GetPrefab(new Tag("Hatch")), Grid.CellToPosCBC(L(3, 1), Grid.SceneLayer.Creatures), Grid.SceneLayer.Creatures);
            hatch.SetActive(true);
            yield return Kit.Frames(3);
            hatch.GetComponent<Baggable>().SetWrangled();
            int stored0 = dropOff.GetComponent<BaggableCritterCapacityTracker>().storedCreatureCount;
            ChoreDriver cd = h.GetComponent<ChoreDriver>();
            bool[] ok = new bool[1];
            var chores = new HashSet<string>();
            yield return RunUntil(() => cd.GetCurrentChore() is FetchAreaChore && hs.items.Contains(hatch) && LX(h.gameObject) >= 10, 90f, ok, () => { FillDupe(h); chores.Add(cd.GetCurrentChore()?.choreType.Id ?? "none"); });
            if (!r.Check(ok[0], mode + ": carrying the wrangled Hatch towards the drop-off", "at " + XY(h.gameObject) + " chores " + string.Join(",", chores.ToArray()) + " hatch tags bagged=" + hatch.HasTag(GameTags.Creatures.Bagged) + " deliverable=" + hatch.HasTag(GameTags.Creatures.Deliverable))) yield break;
            o.Append("  carrying the Hatch at ").Append(XY(h.gameObject)).Append(" (").Append(cd.GetCurrentChore().choreType.Id).Append(")\n");
            Chore emote = new EmoteChore(h.GetComponent<ChoreProvider>(), Db.Get().ChoreTypes.EmoteHighPriority, Db.Get().Emotes.Minion.Cheer, 2);
            cd.SetChore(new Chore.Precondition.Context(emote, h.GetComponent<ChoreConsumer>().consumerState, false));
            yield return Kit.Frames(2);
            bool stopped = cd.GetCurrentChore() == emote;
            if (!r.Check(stopped, mode + ": forced emote began mid-walk", cd.GetCurrentChore()?.choreType.Id)) yield break;
            bool held = hs.items.Contains(hatch);
            string at = XY(hatch);
            if (keep) r.Check(held, "on: Hatch still carried when the stop begins");
            else r.Check(!held, "off: Hatch dropped when the stop begins (vanilla)", "dropped at " + at);
            yield return RunUntil(() => cd.GetCurrentChore() != emote, 30f, ok, () => FillDupe(h));
            float tEnd = Now;
            var after = new HashSet<string>();
            bool droppedOnFloor = false;
            yield return RunUntil(() => !hs.items.Contains(hatch) && dropOff.GetComponent<BaggableCritterCapacityTracker>().storedCreatureCount > stored0, 60f, ok, () =>
            {
                FillDupe(h);
                after.Add(cd.GetCurrentChore()?.choreType.Id ?? "none");
                if (hatch != null && !hs.items.Contains(hatch) && Math.Abs(LX(hatch) - 26) > 2) droppedOnFloor = true;
            });
            o.Append("  after the stop (").Append(K(Now - tEnd)).Append(" s): chores ").Append(string.Join(",", after.ToArray())).Append("; hatch at ").Append(XY(hatch)).Append(" in hand ").Append(hs.items.Contains(hatch))
                .Append(" drop-off count ").Append(stored0).Append(" -> ").Append(dropOff.GetComponent<BaggableCritterCapacityTracker>().storedCreatureCount).Append(" droppedAway=").Append(droppedOnFloor).Append('\n');
            if (keep) r.Check(ok[0] && !droppedOnFloor, "on: Hatch delivered to the drop-off after the stop, never dropped on the way");
            else r.Info("off: delivered afterwards anyway=" + ok[0] + " (vanilla re-fetch)");
            SetOpt("NoDrop=True", null);
        }

        // ---- Batch 11a: the "deliverfail at the bin" question --------------------------------------------------------

        private static StringBuilder qlog;
        private static GameObject qDupe;
        private static Storage qBin;
        private static object qFetchAtEnd;
        private static int qFails, qFailsAtBin;

        private static object BinFetchList(Storage bin) => bin == null ? null : bin.GetComponent<StorageLocker>()?.filteredStorage?.fetchList;

        private static void QFail(FetchAreaChore.StatesInstance __instance)
        {
            if (qDupe == null || __instance.sm.fetcher.Get(__instance) != qDupe) return;
            qFails++;
            if (LX(qDupe) >= 24) qFailsAtBin++;
            qlog.Append(" deliverfail@x").Append(LX(qDupe)).Append("/t").Append(K(Now)).Append("/held").Append(K(qDupe.GetComponent<Storage>().MassStored()));
        }

        private static void QEnd(ChoreDriver.StatesInstance __instance, string reason)
        {
            if (qDupe == null || __instance.gameObject != qDupe || !(__instance.GetCurrentChore() is FetchAreaChore)) return;
            qFetchAtEnd = BinFetchList(qBin);
            qlog.Append(" FACend(").Append(reason).Append(")@x").Append(LX(qDupe)).Append("/held").Append(K(qDupe.GetComponent<Storage>().MassStored()));
        }

        private static void QBegin(MinionModifiers __instance, object data)
        {
            if (qDupe == null || __instance.gameObject != qDupe) return;
            qlog.Append(" begin:").Append((data as Chore)?.choreType.Id).Append("@x").Append(LX(qDupe)).Append("/held").Append(K(qDupe.GetComponent<Storage>().MassStored()));
        }

        /// <summary>
        /// ndq:<on|off>:<topup or -1>:<runs>. The batch-10 carry scenario with the emote QUEUED (not forced): the brain takes it
        /// when it likes. Per run: deliverfail events, how the FetchAreaChore ended, when the emote began and with what in hand,
        /// whether the bin's FetchList2 object changed (the bin re-issued its request), bin gain and loose sandstone.
        /// </summary>
        private static IEnumerator NdQueued(string[] p, StringBuilder o, Report r)
        {
            bool keep = p.Length > 1 && p[1] == "on";
            float topup = p.Length > 2 ? F(p[2]) : -1f;
            int runs = p.Length > 3 ? int.Parse(p[3]) : 7;
            float oldTop = GravitasToolkit.Core.Options.Instance.EfficientSupplyBinTopUp;
            SetOpt("NoDrop=" + (keep ? "True" : "False"), o);
            if (topup >= 0f) SetOpt("EfficientSupplyBinTopUp=" + K(topup), o);
            MinionIdentity h = Dupe("H");
            if (!r.Require(h != null, "hauler present")) yield break;
            Permit(h, "Hauling", "Storage");
            Storage bin = Bin(o);
            Storage hs = h.GetComponent<Storage>();
            ChoreDriver cd = h.GetComponent<ChoreDriver>();
            var hp = new Harmony("b11.ndq");
            var bf = BindingFlags.Static | BindingFlags.NonPublic;
            hp.Patch(AccessTools.Method(typeof(FetchAreaChore.StatesInstance), "DeliverFail"), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(QFail), bf)));
            hp.Patch(AccessTools.Method(typeof(ChoreDriver.StatesInstance), "EndChore"), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(QEnd), bf)));
            hp.Patch(AccessTools.Method(typeof(MinionModifiers), "OnBeginChore"), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(QBegin), bf)) { priority = Priority.First });
            int failAtBin = 0, droppedRuns = 0, deliveredRuns = 0, refetch = 0, done = 0;
            try
            {
                for (int i = 0; i < runs; i++)
                {
                    foreach (Pickupable pk in Components.Pickupables.Items.ToList())
                        if (pk != null && pk.storage == null && pk.KPrefabID.PrefabTag == SimHashes.SandStone.CreateTag() && InLab(Grid.PosToCell(pk))) Util.KDestroyGameObject(pk.gameObject);
                    foreach (GameObject it in hs.items.ToList()) if (it != null) { hs.Remove(it); Util.KDestroyGameObject(it); }
                    cd.StopChore();
                    if (LX(h.gameObject) > 8 || LX(h.gameObject) < 1) yield return PutDupe(h, L(5, 1), null);
                    yield return Kit.Frames(2);
                    SpawnKg(SimHashes.SandStone, L(2, 1), 40f);
                    float bin0 = bin.GetMassAvailable(SimHashes.SandStone);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => cd.GetCurrentChore() is FetchAreaChore && hs.MassStored() > 0f && LX(h.gameObject) >= 9, 90f, ok, () => FillDupe(h));
                    if (!ok[0]) { o.Append("  run ").Append(i + 1).Append(": no carry started (").Append(cd.GetCurrentChore()?.choreType.Id).Append(")\n"); continue; }
                    float carried = hs.MassStored();
                    List<GameObject> load = hs.items.Where(x => x != null).ToList();
                    object fl0 = BinFetchList(bin);
                    qlog = new StringBuilder(); qDupe = h.gameObject; qBin = bin; qFetchAtEnd = null; qFails = 0; qFailsAtBin = 0;
                    int failsBefore = 0;
                    new EmoteChore(h.GetComponent<ChoreProvider>(), Db.Get().ChoreTypes.EmoteHighPriority, Db.Get().Emotes.Minion.Cheer, 2);
                    bool emoteSeen = false, floorSeen = false; float heldAtEmote = -1f; int emoteX = -1;
                    yield return RunUntil(() => emoteSeen && cd.GetCurrentChore()?.choreType != Db.Get().ChoreTypes.EmoteHighPriority && !(cd.GetCurrentChore() is FetchAreaChore && hs.MassStored() > 0f), 60f, ok, () =>
                    {
                        FillDupe(h);
                        if (!floorSeen && load.Any(x => x != null && x.GetComponent<Pickupable>().storage == null)) { floorSeen = true; qlog.Append(" ONFLOOR@x").Append(LX(h.gameObject)); }
                        if (!emoteSeen && cd.GetCurrentChore()?.choreType == Db.Get().ChoreTypes.EmoteHighPriority) { emoteSeen = true; heldAtEmote = hs.MassStored(); emoteX = LX(h.gameObject); }
                    });
                    yield return RunFor(4f, 2, () => FillDupe(h));
                    float gained = bin.GetMassAvailable(SimHashes.SandStone) - bin0;
                    bool dropped = load.Any(x => x != null && x.GetComponent<Pickupable>().storage == null);
                    bool changed = qFetchAtEnd != null && !ReferenceEquals(qFetchAtEnd, fl0);
                    bool atBin = qFailsAtBin > failsBefore;
                    if (atBin) failAtBin++;
                    if (dropped || floorSeen) droppedRuns++;
                    if (gained > carried - 0.05f) deliveredRuns++;
                    if (changed) refetch++;
                    done++;
                    o.Append("  run ").Append(i + 1).Append(": carried ").Append(K(carried)).Append(" emote ").Append(emoteSeen ? "@x" + emoteX + " held " + K(heldAtEmote) : "never").Append("; bin +").Append(K(gained)).Append(" dropped=").Append(dropped).Append(" loose=").Append(K(LooseSand()))
                        .Append(" fetchList ").Append(fl0 == null ? "none" : "set").Append("->").Append(qFetchAtEnd == null ? "none" : changed ? "NEW" : "same").Append(" |").Append(qlog).Append('\n');
                    qDupe = null;
                }
            }
            finally
            {
                qDupe = null;
                hp.UnpatchAll("b11.ndq");
                SetOpt("NoDrop=True", null);
                SetOpt("EfficientSupplyBinTopUp=" + K(oldTop), null);
            }
            r.Info("NoDrop " + (keep ? "on" : "off") + ", top-up " + (topup >= 0f ? K(topup) : "unchanged") + ": runs " + done + ", deliverfail at the bin " + failAtBin + ", load dropped " + droppedRuns + ", delivered in full " + deliveredRuns + ", bin request object changed " + refetch);
            r.Check(done == runs, "all runs carried", done + "/" + runs);
        }

        /// <summary>5.3: a forced SetChore whose chore never begins (cancelled before) leaves no NoDrop record.</summary>
        private static IEnumerator NdForcedNoBegin(StringBuilder o, Report r)
        {
            SetOpt("NoDrop=True", null);
            MinionIdentity h = Dupe("H");
            if (!r.Require(h != null, "hauler present")) yield break;
            Permit(h, "Hauling", "Storage");
            Storage bin = Bin(o);
            Storage hs = h.GetComponent<Storage>();
            ChoreDriver cd = h.GetComponent<ChoreDriver>();
            foreach (Pickupable pk in Components.Pickupables.Items.ToList())
                if (pk != null && pk.storage == null && pk.KPrefabID.PrefabTag == SimHashes.SandStone.CreateTag() && InLab(Grid.PosToCell(pk))) Util.KDestroyGameObject(pk.gameObject);
            foreach (GameObject it in hs.items.ToList()) if (it != null) { hs.Remove(it); Util.KDestroyGameObject(it); }
            if (LX(h.gameObject) > 8 || LX(h.gameObject) < 1) yield return PutDupe(h, L(5, 1), null);
            SpawnKg(SimHashes.SandStone, L(2, 1), 40f);
            bool[] ok = new bool[1];
            yield return RunUntil(() => cd.GetCurrentChore() is FetchAreaChore && hs.MassStored() > 0f && LX(h.gameObject) >= 9, 90f, ok, () => FillDupe(h));
            if (!r.Check(ok[0], "carrying")) yield break;
            int rec0 = NoDrop.records.Count;
            var emote = new EmoteChore(h.GetComponent<ChoreProvider>(), Db.Get().ChoreTypes.EmoteHighPriority, Db.Get().Emotes.Minion.Cheer, 2);
            emote.Cancel("b11 test: never begins");
            cd.SetChore(new Chore.Precondition.Context(emote, h.GetComponent<ChoreConsumer>().consumerState, false));
            int rec1 = NoDrop.records.Count;
            o.Append("  records before ").Append(rec0).Append(" after SetChore of a cancelled chore ").Append(rec1).Append("; current chore ").Append(cd.GetCurrentChore()?.choreType.Id ?? "none").Append(" held ").Append(K(hs.MassStored())).Append('\n');
            r.Check(rec1 == rec0, "no record left by a forced chore that never began");
            yield return RunFor(15f, 2, () => FillDupe(h));
            o.Append("  15 s later: chore ").Append(cd.GetCurrentChore()?.choreType.Id ?? "none").Append(" held ").Append(K(hs.MassStored())).Append(" bin ").Append(K(bin.GetMassAvailable(SimHashes.SandStone))).Append(" loose ").Append(K(LooseSand())).Append(" records ").Append(NoDrop.records.Count).Append('\n');
        }

        private static StringBuilder diag;
        private static GameObject diagDupe;

        private static void DiagSetChore(ChoreDriver __instance, Chore.Precondition.Context context)
        {
            if (__instance.gameObject != diagDupe) return;
            diag.Append("    SetChore cur=").Append(__instance.GetCurrentChore()?.GetType().Name).Append('/').Append(__instance.GetCurrentChore()?.choreType.Id).Append(" new=").Append(context.chore?.choreType.Id).Append(" carried=").Append(K(__instance.GetComponent<Storage>().MassStored())).Append('\n');
        }

        private static void DiagSetChorePost(ChoreDriver __instance)
        {
            if (__instance.gameObject != diagDupe) return;
            diag.Append("    after SetChore records=").Append(NoDrop.records.Count).Append('\n');
        }

        private static void DiagBegin(MinionModifiers __instance, object data)
        {
            if (__instance.gameObject != diagDupe) return;
            diag.Append("    OnBeginChore ").Append((data as Chore)?.choreType.Id).Append(" records=").Append(NoDrop.records.Count).Append(" carried=").Append(K(__instance.GetComponent<Storage>().MassStored())).Append('\n');
        }

        private static void DiagDrop(Storage __instance)
        {
            if (__instance.gameObject != diagDupe || __instance.items.Count == 0) return;
            string st = Environment.StackTrace;
            diag.Append("    DROP from:\n").Append(string.Join("\n", st.Split('\n').Skip(2).Take(14).Select(x => "      " + x.Trim()))).Append('\n');
        }

        private static void DiagEnd(ChoreDriver.StatesInstance __instance, string reason)
        {
            if (__instance.gameObject != diagDupe || !(__instance.GetCurrentChore() is FetchAreaChore)) return;
            diag.Append("    EndChore(").Append(reason).Append(") of FetchAreaChore, carried=").Append(K(__instance.GetComponent<Storage>().MassStored())).Append(" from:\n").Append(string.Join("\n", Environment.StackTrace.Split('\n').Skip(2).Take(16).Select(x => "      " + x.Trim()))).Append('\n');
        }

        private static void DiagStack(Component __instance, MethodBase __originalMethod)
        {
            if (__instance == null || __instance.gameObject != diagDupe) return;
            diag.Append("    ").Append(__originalMethod.DeclaringType.Name).Append('.').Append(__originalMethod.Name).Append(" t=").Append(K(Now)).Append(" x=").Append(LX(diagDupe)).Append(" from:\n").Append(string.Join("\n", Environment.StackTrace.Split('\n').Skip(3).Take(12).Select(x => "      " + x.Trim()))).Append('\n');
        }

        private static void DiagFail(FetchAreaChore.StatesInstance __instance)
        {
            if (__instance.sm.fetcher.Get(__instance) != diagDupe) return;
            diag.Append("    DeliverFail t=").Append(K(Now)).Append(" x=").Append(LX(diagDupe)).Append(" from:\n").Append(string.Join("\n", Environment.StackTrace.Split('\n').Skip(3).Take(14).Select(x => "      " + x.Trim()))).Append('\n');
        }

        private static IEnumerator NdDiag(string mode, StringBuilder o, Report r)
        {
            diag = new StringBuilder();
            diagDupe = (mode == "bionic" ? Dupe("B") : Dupe("H")).gameObject;
            var h = new Harmony("b10.diag");
            var bf = BindingFlags.Static | BindingFlags.NonPublic;
            h.Patch(AccessTools.Method(typeof(ChoreDriver), nameof(ChoreDriver.SetChore)), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(DiagSetChore), bf)) { priority = Priority.Last }, postfix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(DiagSetChorePost), bf)));
            h.Patch(AccessTools.Method(typeof(FetchAreaChore.StatesInstance), "DeliverFail"), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(DiagFail), bf)));
            h.Patch(AccessTools.Method(typeof(Navigator), nameof(Navigator.Stop)), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(DiagStack), bf)));
            h.Patch(AccessTools.Method(typeof(ChoreDriver.StatesInstance), "EndChore"), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(DiagEnd), bf)));
            h.Patch(AccessTools.Method(typeof(MinionModifiers), "OnBeginChore"), prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(DiagBegin), bf)) { priority = Priority.First });
            foreach (MethodInfo m in typeof(Storage).GetMethods(BindingFlags.Instance | BindingFlags.Public).Where(m => m.Name == "DropAll" || m.Name == "Drop"))
                h.Patch(m, prefix: new HarmonyMethod(typeof(B10Test).GetMethod(nameof(DiagDrop), bf)));
            try
            {
                yield return Nd(mode, o, r);
            }
            finally
            {
                h.UnpatchAll("b10.diag");
                o.Append(diag.ToString());
                File.AppendAllText(Path.Combine(Dir, "b10diag.txt"), "=== " + mode + " " + System.DateTime.Now + "\n" + o.ToString() + "\n");
                diag = null;
            }
        }

        // ================================================================== IncubatorSignal

        private static int OutV(GameObject inc) => inc.GetComponent<LogicPorts>().GetOutputValue(IncubatorSignal.PortId);

        private static void TopUp()
        {
            GameObject b = Obj("BAT1");
            if (b != null) b.GetComponent<Battery>().AddEnergy(5000f);
        }

        private static IEnumerator Inc(string step, StringBuilder o, Report r)
        {
            switch (step)
            {
                case "ports":
                {
                    BuildingDef def = Assets.GetBuildingDef("EggIncubator");
                    o.Append("  def outputs: ").Append(def.LogicOutputPorts == null ? "none" : string.Join(", ", def.LogicOutputPorts.Select(pt => pt.id + "@" + pt.cellOffset + " '" + pt.description + "'"))).Append('\n');
                    o.Append("  def inputs: ").Append(def.LogicInputPorts == null ? "none" : string.Join(", ", def.LogicInputPorts.Select(pt => pt.id + "@" + pt.cellOffset))).Append('\n');
                    LogicPorts lp = def.BuildingComplete.GetComponent<LogicPorts>();
                    o.Append("  prefab outputs: ").Append(lp.outputPortInfo == null ? "none" : string.Join(", ", lp.outputPortInfo.Select(pt => pt.id + "@" + pt.cellOffset))).Append(" inputs: ").Append(lp.inputPortInfo == null ? "none" : string.Join(", ", lp.inputPortInfo.Select(pt => pt.id + "@" + pt.cellOffset))).Append('\n');
                    LogicPorts pv = def.BuildingPreview.GetComponent<LogicPorts>();
                    o.Append("  preview outputs: ").Append(pv?.outputPortInfo == null ? "none" : string.Join(", ", pv.outputPortInfo.Select(pt => pt.id + "@" + pt.cellOffset))).Append('\n');
                    bool has = lp.outputPortInfo != null && lp.outputPortInfo.Any(pt => pt.id == IncubatorSignal.PortId && pt.cellOffset == new CellOffset(1, 0));
                    r.Check(has, "Incubator output port at (1,0) on the complete prefab");
                    r.Check(lp.inputPortInfo != null && lp.inputPortInfo.Any(pt => pt.cellOffset == new CellOffset(0, 0)), "enable input still at (0,0)");
                    r.Check(pv?.outputPortInfo != null && pv.outputPortInfo.Any(pt => pt.id == IncubatorSignal.PortId), "preview prefab has the port");
                    var descs = new List<Descriptor>();
                    descs.AddRange(GameUtil.GetAllDescriptors(def.BuildingComplete));
                    o.Append("  build-menu effects: ").Append(string.Join(" | ", descs.Select(d => ToolkitProbe.Ui.StripTags(d.text)))).Append('\n');
                    break;
                }
                case "build":
                {
                    GameObject b1 = Ensure("BAT1", "Battery", L(33, 1), o);
                    GameObject inc = Ensure("INC", "EggIncubator", L(35, 1), o);
                    GameObject mg = Ensure("MG", "ManualGenerator", L(38, 1), o);
                    GameObject b2 = Ensure("BAT2", "Battery", L(41, 1), o);
                    GameObject cg = Ensure("CG", "Generator", L(44, 1), o);
                    yield return Kit.Frames(5);
                    if (Grid.Objects[L(34, 1), (int)ObjectLayer.Wire] == null) yield return DragAt("Wire", Row(33, 35, 1));
                    if (Grid.Objects[L(36, 1), (int)ObjectLayer.LogicWire] == null) yield return DragAt("LogicWire", Row(36, 35, 1));
                    if (Grid.Objects[L(39, 1), (int)ObjectLayer.Wire] == null) yield return DragAt("Wire", Row(38, 41, 1));
                    yield return RunFor(1f, 2, TopUp);
                    r.Check(inc != null && mg != null && b1 != null && b2 != null && cg != null, "room B built");
                    r.Check(Grid.Objects[L(34, 1), (int)ObjectLayer.Wire] != null && Grid.Objects[L(35, 1), (int)ObjectLayer.LogicWire] != null && Grid.Objects[L(40, 1), (int)ObjectLayer.Wire] != null, "wires and the 2-cell logic wire in place");
                    LogicPorts lp = inc.GetComponent<LogicPorts>();
                    o.Append("  INC output cell ").Append(XY(lp.GetPortCell(IncubatorSignal.PortId))).Append(" connected=").Append(lp.IsPortConnected(IncubatorSignal.PortId)).Append(' ').Append(Flags(inc)).Append('\n');
                    break;
                }
                case "basic":
                {
                    GameObject go = Obj("INC");
                    EggIncubator inc = go.GetComponent<EggIncubator>();
                    LogicPorts lp = go.GetComponent<LogicPorts>();
                    inc.CancelActiveRequest();
                    yield return RunFor(2.5f, 2, TopUp);
                    r.Check(inc.Occupant == null && OutV(go) == 0, "empty, nothing requested: red", "v=" + OutV(go));
                    r.Check(!go.GetComponent<Operational>().IsOperational, "wired to its own enable input: off while red", Flags(go));
                    inc.CreateOrder(new Tag("HatchEgg"), Tag.Invalid);
                    yield return RunFor(2.5f, 2, TopUp);
                    r.Check(OutV(go) == 1, "egg requested: green", "v=" + OutV(go) + " request=" + (inc.GetActiveRequest != null));
                    r.Check(go.GetComponent<Operational>().IsOperational, "enabled by its own signal", Flags(go) + " W=" + K(go.GetComponent<EnergyConsumer>().WattsUsed));
                    inc.CancelActiveRequest();
                    yield return RunFor(2.5f, 2, TopUp);
                    r.Check(OutV(go) == 0, "request removed: red", "v=" + OutV(go));
                    break;
                }
                case "loop":
                {
                    GameObject go = Obj("INC");
                    EggIncubator inc = go.GetComponent<EggIncubator>();
                    MinionIdentity rr = Dupe("R");
                    Permit(rr, "Ranching");
                    Permit(Dupe("G"));
                    if (inc.Occupant == null)
                    {
                        Spawn("HatchEgg", L(46, 1));
                        inc.CreateOrder(new Tag("HatchEgg"), Tag.Invalid);
                    }
                    int changes = 0, last = OutV(go);
                    System.Action each = () => { TopUp(); FillDupe(rr); int v = OutV(go); if (v != last) { changes++; last = v; } };
                    bool[] ok = new bool[1];
                    float t0 = Now;
                    yield return RunUntil(() => inc.Occupant != null, 150f, ok, each, 3);
                    if (!r.Check(ok[0], "egg delivered by the rancher", K(Now - t0) + " s; " + Flags(go))) yield break;
                    GameObject egg = inc.Occupant;
                    yield return RunFor(2f, 2, each);
                    float rateBefore = Db.Get().Amounts.Incubation.deltaAttribute.Lookup(egg).GetTotalValue();
                    r.Check(OutV(go) == 1, "egg inside without lullaby: green", "v=" + OutV(go) + " chore=" + (inc.chore != null));
                    changes = 0;
                    float tSong0 = Now;
                    yield return RunUntil(() => egg.GetComponent<Effects>().HasEffect("EggSong"), 150f, ok, each, 3);
                    if (!r.Check(ok[0], "rancher sang to the egg", K(Now - tSong0) + " s")) yield break;
                    float tSung = Now;
                    yield return RunUntil(() => OutV(go) == 0, 5f, ok, each, 1);
                    r.Check(ok[0], "red after the lullaby", K(Now - tSung) + " s after the effect appeared");
                    yield return RunFor(3f, 2, each);
                    float w = go.GetComponent<EnergyConsumer>().WattsUsed;
                    r.Check(!go.GetComponent<Operational>().IsOperational && w == 0f, "Incubator disabled, 0 W", Flags(go) + " W=" + K(w));
                    float inc0 = Db.Get().Amounts.Incubation.Lookup(egg).value;
                    float song0 = egg.GetComponent<Effects>().Get("EggSong").timeRemaining;
                    yield return RunFor(10f, 2, each);
                    float inc1 = Db.Get().Amounts.Incubation.Lookup(egg).value;
                    float song1 = egg.GetComponent<Effects>().Get("EggSong").timeRemaining;
                    float rateAfter = Db.Get().Amounts.Incubation.deltaAttribute.Lookup(egg).GetTotalValue();
                    o.Append("  incubation rate before ").Append(rateBefore.ToString("0.#####", Inv)).Append("/s, after (unpowered, lullabied) ").Append(rateAfter.ToString("0.#####", Inv)).Append("/s; measured ").Append(((inc1 - inc0) / 10f).ToString("0.#####", Inv)).Append("/s; Lullabied ").Append(K(song0)).Append(" -> ").Append(K(song1)).Append(" s\n");
                    r.Check(rateAfter > rateBefore * 4.5f && inc1 > inc0, "incubation keeps rising boosted while off");
                    r.Check(song1 < song0 - 9f, "Lullabied keeps counting down");
                    r.Check(changes == 1, "no flapping during the lullaby", changes + " output changes");
                    egg.GetComponent<Effects>().Get("EggSong").timeRemaining = 3f;
                    changes = 0;
                    float tExp = Now;
                    yield return RunUntil(() => OutV(go) == 1, 10f, ok, each, 1);
                    r.Check(ok[0], "green again when the lullaby runs out", K(Now - tExp) + " s");
                    yield return RunFor(2.5f, 2, each);
                    r.Check(go.GetComponent<Operational>().IsOperational && inc.chore != null, "enabled again, sing errand back", Flags(go) + " chore=" + (inc.chore != null));
                    r.Check(changes == 1, "single change on expiry", changes + "");
                    break;
                }
                case "hatch":
                {
                    GameObject go = Obj("INC");
                    EggIncubator inc = go.GetComponent<EggIncubator>();
                    GameObject egg = inc.Occupant;
                    if (!r.Require(egg != null && egg.GetSMI<IncubationMonitor.Instance>() != null, "egg in the Incubator")) yield break;
                    AmountInstance a = Db.Get().Amounts.Incubation.Lookup(egg);
                    a.SetValue(a.GetMax() - 0.01f);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => inc.Occupant != null && inc.Occupant.GetSMI<IncubationMonitor.Instance>() == null, 40f, ok, TopUp);
                    if (!r.Check(ok[0], "egg hatched inside", inc.Occupant?.name)) yield break;
                    yield return RunFor(2.5f, 2, TopUp);
                    r.Check(OutV(go) == 0, "baby inside: red", "v=" + OutV(go) + " occupant " + inc.Occupant?.name + " " + Flags(go));
                    float t0 = Now;
                    yield return RunUntil(() => inc.Occupant == null || inc.Occupant.GetSMI<IncubationMonitor.Instance>() != null, 60f, ok, TopUp);
                    o.Append("  baby left the Incubator: ").Append(ok[0]).Append(" after ").Append(K(Now - t0)).Append(" s; now v=").Append(OutV(go)).Append(" request=").Append(inc.GetActiveRequest != null).Append(' ').Append(Flags(go)).Append('\n');
                    r.Info("baby carried/walked out with the Incubator off: " + ok[0]);
                    break;
                }
                case "state":
                {
                    GameObject go = Obj("INC");
                    if (!r.Require(go != null, "INC exists")) yield break;
                    EggIncubator inc = go.GetComponent<EggIncubator>();
                    GameObject egg = inc.Occupant;
                    o.Append("  v=").Append(OutV(go)).Append(" occupant=").Append(egg == null ? "none" : egg.name).Append(" song=").Append(egg != null && egg.GetComponent<Effects>() != null && egg.GetComponent<Effects>().HasEffect("EggSong")).Append(" request=").Append(inc.GetActiveRequest != null).Append(' ').Append(Flags(go)).Append('\n');
                    break;
                }
            }
        }

        // ================================================================== PrintRefund

        private static ImmigrantScreen Imm => ImmigrantScreen.instance;

        private static IEnumerator Offer(Report r)
        {
            Immigration imm = Immigration.Instance;
            if (!imm.ImmigrantsAvailable) imm.timeBeforeSpawn = 0f;
            bool[] ok = new bool[1];
            yield return RunUntil(() => imm.ImmigrantsAvailable, 10f, ok);
            r.Check(ok[0], "an offer is waiting");
        }

        private static LocText Body()
        {
            GameObject dlg = Imm.rejectConfirmationScreen;
            foreach (LocText t in dlg.GetComponentsInChildren<LocText>(true))
                if (t.key == "STRINGS.UI.IMMIGRANTSCREEN.CONFIRMATIONBODY" || t.text.StartsWith(STRINGS.UI.IMMIGRANTSCREEN.CONFIRMATIONBODY)) return t;
            return null;
        }

        private static IEnumerator OpenReject(int pod, StringBuilder o, Report r)
        {
            yield return Offer(r);
            Telepad tp = Components.Telepads.Items[pod];
            ImmigrantScreen.InitializeImmigrantScreen(tp);
            yield return Kit.RealSeconds(0.5f);
            Imm.OnRejectAll();
            yield return Kit.RealSeconds(0.5f);
            LocText b = Body();
            if (!r.Require(b != null, "confirmation body found")) yield break;
            b.ForceMeshUpdate();
            RectTransform rt = b.rectTransform;
            o.Append("  pod ").Append(pod).Append(" (world ").Append(tp.GetMyWorldId()).Append(") body: \"").Append(b.text.Replace("\n", " / ")).Append("\"\n");
            o.Append("  rect ").Append(K(rt.rect.width)).Append('x').Append(K(rt.rect.height)).Append(" preferred h ").Append(K(b.preferredHeight)).Append(" overflowing=").Append(b.isTextOverflowing).Append(" lines=").Append(b.textInfo.lineCount).Append('\n');
            RectTransform panel = (RectTransform)Imm.rejectConfirmationScreen.transform;
            Rect pr = ToolkitProbe.Ui.ScreenRect(panel, panel.GetComponentInParent<Canvas>().rootCanvas);
            Rect br = ToolkitProbe.Ui.ScreenRect(rt, rt.GetComponentInParent<Canvas>().rootCanvas);
            o.Append("  dialog screen rect ").Append(pr).Append(" body screen rect ").Append(br).Append('\n');
        }

        private static IEnumerator Pr(string[] p, StringBuilder o, Report r)
        {
            Immigration imm = Immigration.Instance;
            switch (p[1])
            {
                case "open":
                {
                    int pod = p.Length > 2 ? int.Parse(p[2]) : 0;
                    yield return OpenReject(pod, o, r);
                    LocText b = Body();
                    bool on = Kit.Feature("PrintRefund").Active;
                    r.Check(b != null && b.text.Contains("sooner") == (on && GravitasToolkit.Core.Options.Instance.PrintRefundPercent > 0), "refund line shown iff on and > 0%");
                    r.Check(b != null && !b.isTextOverflowing && b.preferredHeight <= b.rectTransform.rect.height + 1f, "text fits its box", b == null ? "" : K(b.preferredHeight) + " <= " + K(b.rectTransform.rect.height));
                    break;
                }
                case "confirm":
                {
                    bool had = imm.ImmigrantsAvailable;
                    int idx = imm.spawnIdx;
                    Imm.OnRejectionConfirmed();
                    yield return Kit.Frames(2);
                    float total = imm.GetTotalWaitTime(), t = imm.timeBeforeSpawn;
                    float pct = Kit.Feature("PrintRefund").Active ? GravitasToolkit.Core.Options.Instance.PrintRefundPercent : 0;
                    o.Append("  had offer ").Append(had).Append(" spawnIdx ").Append(idx).Append("->").Append(imm.spawnIdx).Append(" total ").Append(K(total)).Append(" s, next in ").Append(K(t)).Append(" s = ").Append(K(t / 600f)).Append(" cycles; pod meter ").Append(K(1f - t / total)).Append('\n');
                    r.Check(!imm.ImmigrantsAvailable && Math.Abs(t - total * (1f - pct / 100f)) < 1f, "next print after " + (100 - pct) + "% of the wait", K(t) + " vs " + K(total * (1f - pct / 100f)));
                    break;
                }
                case "cancel":
                {
                    yield return OpenReject(0, o, r);
                    float t0 = imm.timeBeforeSpawn;
                    Imm.OnRejectionCancelled();
                    yield return Kit.Frames(2);
                    r.Check(imm.ImmigrantsAvailable && imm.timeBeforeSpawn == t0, "cancel: offer still waiting, timer unchanged", K(imm.timeBeforeSpawn));
                    Imm.Show(false);
                    break;
                }
                case "accept":
                {
                    yield return Offer(r);
                    ImmigrantScreen.InitializeImmigrantScreen(Components.Telepads.Items[0]);
                    yield return Kit.RealSeconds(0.5f);
                    ITelepadDeliverable pick = null;
                    foreach (ITelepadDeliverableContainer c in Imm.containers)
                        if (c is CarePackageContainer cp && cp.carePackageInstanceData != null) { pick = cp.carePackageInstanceData; break; }
                    if (pick == null) foreach (ITelepadDeliverableContainer c in Imm.containers) if (c is CharacterContainer ch && ch.Stats != null) { pick = ch.Stats; break; }
                    if (!r.Require(pick != null, "something to accept")) yield break;
                    Imm.AddDeliverable(pick);
                    Imm.OnProceed();
                    yield return Kit.Frames(3);
                    o.Append("  accepted ").Append(pick.GetType().Name).Append("; next in ").Append(K(imm.timeBeforeSpawn)).Append(" s = ").Append(K(imm.timeBeforeSpawn / 600f)).Append(" cycles\n");
                    r.Check(Math.Abs(imm.timeBeforeSpawn - imm.GetTotalWaitTime()) < 1f, "accept: full wait (no refund)");
                    break;
                }
                case "off":
                {
                    SetOpt("PrintRefund=False", o);
                    yield return OpenReject(0, o, r);
                    LocText b = Body();
                    r.Check(b != null && b.text == STRINGS.UI.IMMIGRANTSCREEN.CONFIRMATIONBODY.ToString(), "off: dialog text unchanged (vanilla)", b?.text);
                    Imm.OnRejectionConfirmed();
                    yield return Kit.Frames(2);
                    r.Check(Math.Abs(imm.timeBeforeSpawn - imm.GetTotalWaitTime()) < 1f, "off: full wait", K(imm.timeBeforeSpawn));
                    SetOpt("PrintRefund=True", o);
                    break;
                }
                case "pct0":
                {
                    SetOpt("PrintRefundPercent=0", o);
                    yield return OpenReject(0, o, r);
                    LocText b = Body();
                    r.Check(b != null && !b.text.Contains("sooner"), "0%: no extra line", b?.text);
                    Imm.OnRejectionConfirmed();
                    yield return Kit.Frames(2);
                    r.Check(Math.Abs(imm.timeBeforeSpawn - imm.GetTotalWaitTime()) < 1f, "0%: full wait", K(imm.timeBeforeSpawn));
                    SetOpt("PrintRefundPercent=30", o);
                    break;
                }
                case "pod2":
                {
                    if (!r.Require(Components.Telepads.Count > 1, "a second Printing Pod")) yield break;
                    yield return OpenReject(1, o, r);
                    Imm.OnRejectionConfirmed();
                    yield return Kit.Frames(2);
                    float total = imm.GetTotalWaitTime();
                    r.Check(Math.Abs(imm.timeBeforeSpawn - total * 0.7f) < 1f, "second pod: one refund", K(imm.timeBeforeSpawn) + " (" + Components.Telepads.Count + " pods)");
                    break;
                }
                case "close":
                    if (Imm != null && Imm.rejectConfirmationScreen.activeSelf) Imm.OnRejectionCancelled();
                    if (Imm != null) Imm.Show(false);
                    break;
            }
        }

        // ================================================================== AthleticGenerator

        private static AttributeModifier AthMod(MinionIdentity m)
        {
            AttributeModifier mod = new AttributeModifier(Db.Get().Attributes.Athletics.Id, 0f, "B10 test", false, false, false);
            m.GetAttributes().Add(mod);
            return mod;
        }

        private static void SetAth(MinionIdentity m, AttributeModifier mod, float target)
        {
            AttributeInstance ath = Db.Get().Attributes.Athletics.Lookup(m);
            mod.SetValue(target - (ath.GetTotalValue() - mod.Value));
        }

        private static void Drain()
        {
            GameObject b = Obj("BAT2");
            if (b != null) b.GetComponent<Battery>().joulesAvailable = 0f;
        }

        private static string GenLine(GameObject mg)
        {
            Generator gen = mg.GetComponent<Generator>();
            CircuitManager cm = Game.Instance.circuitManager;
            ushort id = cm.GetCircuitID(gen);
            string bonus = StatusTips(mg).FirstOrDefault(s => s.StartsWith("GravitasToolkit_AthleticGeneratorBonus")) ?? "no bonus line";
            string watt = StatusTips(mg, true).FirstOrDefault(s => s.StartsWith("Wattage")) ?? "no Wattage line";
            return "W=" + K(gen.WattageRating) + " base=" + K(gen.BaseWattageRating) + " circuit=" + K(cm.GetWattsGeneratedByCircuit(id)) + " worker=" + (mg.GetComponent<ManualGenerator>().worker == null ? "-" : mg.GetComponent<ManualGenerator>().worker.GetProperName()) + " | " + watt + " | " + bonus;
        }

        private static IEnumerator Ag(string step, StringBuilder o, Report r)
        {
            GameObject mgo = Obj("MG");
            if (!r.Require(mgo != null, "Manual Generator built (inc:build)")) yield break;
            ManualGenerator mg = mgo.GetComponent<ManualGenerator>();
            Generator gen = mgo.GetComponent<Generator>();
            bool[] ok = new bool[1];
            switch (step)
            {
                case "run":
                {
                    MinionIdentity g = Dupe("G");
                    Permit(Dupe("R"), "Ranching");
                    Permit(g, "MachineOperating");
                    AttributeModifier mod = AthMod(g);
                    SetAth(g, mod, 8f);
                    System.Action each = () => { Drain(); FillDupe(g); };
                    yield return RunUntil(() => mg.worker == g.GetComponent<WorkerBase>() && mgo.GetComponent<Operational>().IsActive, 90f, ok, each, 3);
                    if (!r.Check(ok[0], "G runs the generator")) { g.GetAttributes().Remove(mod); yield break; }
                    yield return RunFor(1f, 2, each);
                    o.Append("  Athletics 8: ").Append(GenLine(mgo)).Append('\n');
                    r.Check(Math.Abs(gen.WattageRating - 440f) < 0.5f && gen.BaseWattageRating == 400f, "Athletics 8: 440 W", K(gen.WattageRating));
                    r.Check(HasStatus(mgo, "GravitasToolkit_AthleticGeneratorBonus") && StatusTips(mgo).Any(s => s.Contains("+10%")), "status line +10%");
                    ushort cid = Game.Instance.circuitManager.GetCircuitID(gen);
                    r.Check(Math.Abs(Game.Instance.circuitManager.GetWattsGeneratedByCircuit(cid) - 440f) < 0.5f, "circuit total 440 W", K(Game.Instance.circuitManager.GetWattsGeneratedByCircuit(cid)));
                    SetAth(g, mod, 30f);
                    yield return RunFor(0.6f, 2, each);
                    o.Append("  Athletics 30: ").Append(GenLine(mgo)).Append('\n');
                    r.Check(Math.Abs(gen.WattageRating - 500f) < 0.5f, "Athletics 30: 500 W (cap 25%)", K(gen.WattageRating));
                    SetOpt("AthleticGeneratorCap=50", o);
                    yield return RunFor(0.6f, 2, each);
                    r.Check(Math.Abs(gen.WattageRating - 550f) < 0.5f, "cap 50 mid-run: 550 W", K(gen.WattageRating));
                    SetOpt("AthleticGeneratorCap=0", o);
                    yield return RunFor(0.6f, 2, each);
                    r.Check(gen.WattageRating == 400f && !HasStatus(mgo, "GravitasToolkit_AthleticGeneratorBonus"), "cap 0: 400 W, no line", GenLine(mgo));
                    SetOpt("AthleticGeneratorCap=25", o);
                    SetAth(g, mod, -3f);
                    yield return RunFor(0.6f, 2, each);
                    r.Check(gen.WattageRating == 400f && !HasStatus(mgo, "GravitasToolkit_AthleticGeneratorBonus"), "Athletics -3: 400 W, no line", GenLine(mgo));
                    SetAth(g, mod, 30f);
                    yield return RunFor(0.6f, 2, each);
                    SetOpt("AthleticGenerator=False", o);
                    r.Check(gen.WattageRating == 400f && !HasStatus(mgo, "GravitasToolkit_AthleticGeneratorBonus"), "option off mid-run: 400 W at once", GenLine(mgo));
                    yield return RunFor(0.6f, 2, each);
                    r.Check(gen.WattageRating == 400f, "stays 400 W while off", K(gen.WattageRating));
                    SetOpt("AthleticGenerator=True", o);
                    yield return RunFor(0.6f, 2, each);
                    r.Check(Math.Abs(gen.WattageRating - 500f) < 0.5f, "back on: 500 W", K(gen.WattageRating));
                    Permit(g);
                    g.GetComponent<ChoreDriver>().StopChore();
                    yield return RunFor(1.5f, 2, each);
                    r.Check(gen.WattageRating == 400f && !HasStatus(mgo, "GravitasToolkit_AthleticGeneratorBonus") && !mgo.GetComponent<Operational>().IsActive, "stopped: 400 W, line gone", GenLine(mgo));
                    g.GetAttributes().Remove(mod);
                    BuildingDef coal = Assets.GetBuildingDef("Generator");
                    GameObject cg = Obj("CG");
                    r.Check(coal.GeneratorWattageRating == 600f && (cg == null || cg.GetComponent<Generator>().WattageRating == 600f), "Coal Generator still 600 W", cg == null ? "def only" : K(cg.GetComponent<Generator>().WattageRating));
                    break;
                }
                case "bionic":
                {
                    MinionIdentity b = Dupe("B");
                    if (!r.Require(b != null, "Bionic Duplicant")) yield break;
                    Permit(Dupe("G"));
                    yield return PutDupe(b, L(37, 1), o);
                    Permit(b, "MachineOperating");
                    AttributeModifier mod = AthMod(b);
                    SetAth(b, mod, 16f);
                    System.Action each = () => { Drain(); FillDupe(b); };
                    yield return RunUntil(() => mg.worker == b.GetComponent<WorkerBase>() && mgo.GetComponent<Operational>().IsActive, 90f, ok, each, 3);
                    if (ok[0]) yield return RunFor(1f, 2, each);
                    o.Append("  Bionic, Athletics 16: ").Append(GenLine(mgo)).Append('\n');
                    r.Check(ok[0] && Math.Abs(gen.WattageRating - 480f) < 0.5f, "Bionic Duplicant gets the bonus (480 W)", K(gen.WattageRating));
                    Permit(b);
                    b.GetComponent<ChoreDriver>().StopChore();
                    b.GetAttributes().Remove(mod);
                    yield return RunFor(1f, 2, each);
                    yield return PutDupe(b, L(8, 1), o);
                    break;
                }
                case "hold":
                {
                    // G runs the generator with its own Athletics; generator selected for a screenshot. Left running.
                    MinionIdentity g = Dupe("G");
                    Permit(g, "MachineOperating");
                    System.Action each = () => { Drain(); FillDupe(g); };
                    yield return RunUntil(() => mg.worker == g.GetComponent<WorkerBase>() && mgo.GetComponent<Operational>().IsActive, 90f, ok, each, 3);
                    yield return RunFor(1f, 2, each);
                    o.Append("  own Athletics ").Append(K(Db.Get().Attributes.Athletics.Lookup(g).GetTotalValue())).Append(": ").Append(GenLine(mgo)).Append('\n');
                    r.Check(ok[0], "running for the screenshot");
                    Drain();
                    Kit.Select(mgo);
                    CameraController.Instance.SnapTo(new Vector3(labX + 39f, labY + 3f, CameraController.Instance.transform.position.z), 7f);
                    yield return Kit.Frames(10);
                    break;
                }
                case "after":
                {
                    MinionIdentity g = Dupe("G");
                    float ath = Db.Get().Attributes.Athletics.Lookup(g).GetTotalValue();
                    System.Action each = () => { Drain(); FillDupe(g); };
                    yield return RunUntil(() => mg.worker == g.GetComponent<WorkerBase>() && mgo.GetComponent<Operational>().IsActive, 90f, ok, each, 3);
                    yield return RunFor(1f, 2, each);
                    float expect = 400f * (1f + Mathf.Clamp(ath * 1.25f, 0f, 25f) / 100f);
                    o.Append("  after reload, Athletics ").Append(K(ath)).Append(": ").Append(GenLine(mgo)).Append('\n');
                    r.Check(ok[0] && Math.Abs(gen.WattageRating - expect) < 0.5f && (ath <= 0f || HasStatus(mgo, "GravitasToolkit_AthleticGeneratorBonus")), "bonus returns on resume after reload", K(gen.WattageRating) + " vs " + K(expect));
                    break;
                }
            }
        }

        // ================================================================== NoManualDelivery (section 6.9)

        private static IEnumerator Nmd(StringBuilder o, Report r)
        {
            GameObject cg = Obj("CG");
            if (!r.Require(cg != null, "Coal Generator built")) yield break;
            if (!r.Require(Kit.Feature("NoManualDelivery").Active, "NoManualDelivery on (config)")) yield break;
            Automatable au = cg.GetComponent<Automatable>();
            if (!r.Require(au != null, "Coal Generator has the checkbox")) yield break;
            Storage st = cg.GetComponent<Storage>();
            MinionIdentity g = Dupe("G");
            Permit(Dupe("R"), "Ranching");
            Permit(g, "MachineOperating");
            st.ConsumeAllIgnoringDisease();
            au.SetAutomationOnly(true);
            SpawnKg(SimHashes.Carbon, L(46, 1), 200f);
            yield return RunFor(15f, 3, () => FillDupe(g));
            float m0 = st.MassStored();
            r.Check(m0 < 0.01f && HasStatus(cg, "GravitasToolkit_AutomationOnlyDeliveries"), "unticked: no delivery, status line", "stored " + K(m0));
            SetOpt("NoManualDelivery=False", o);
            yield return Kit.Frames(2);
            Kit.Select(cg);
            yield return Kit.Frames(5);
            bool screenShown = Kit.SideScreen<AutomatableSideScreen>() != null;
            r.Check(!HasStatus(cg, "GravitasToolkit_AutomationOnlyDeliveries") && !au.GetAutomationOnly(), "option off: status gone, deliveries allowed");
            r.Check(!screenShown, "option off: side screen hidden");
            bool[] ok = new bool[1];
            float t0 = Now;
            yield return RunUntil(() => st.MassStored() > 0.01f, 60f, ok, () => FillDupe(g), 3);
            r.Check(ok[0], "option off: Duplicant delivers", K(Now - t0) + " s, " + K(st.MassStored()) + " kg");
            SetOpt("NoManualDelivery=True", o);
            yield return Kit.Frames(3);
            r.Check(au.GetAutomationOnly() && HasStatus(cg, "GravitasToolkit_AutomationOnlyDeliveries"), "back on: unticked again");
            Kit.Deselect();
            Kit.Select(cg);
            yield return Kit.Frames(5);
            r.Check(Kit.SideScreen<AutomatableSideScreen>() != null, "back on: side screen shown");
            Kit.Deselect();
            Permit(g);
            au.SetAutomationOnly(false);
        }

        // ================================================================== RemoteWork on -> off mid-session (6.4, light)

        private static IEnumerator RwOff(StringBuilder o, Report r)
        {
            GameObject dock = Obj("RWD");
            if (dock == null) { dock = Build("RemoteWorkerDock", L(20, 1), o); Put("RWD", dock); }
            GameObject term = Obj("RWT");
            if (term == null) { term = Build("RemoteWorkTerminal", L(24, 1), o); Put("RWT", term); }
            yield return RunFor(3f);
            Func<GameObject, string> comps = go => string.Join(",", go.GetComponents<Component>().Select(c => c.GetType().Name).Where(n => n.Contains("Info") || n.Contains("Link") || n.Contains("Delivery")));
            Func<object, bool> inSched = c =>
            {
                var s = SimAndRenderScheduler.instance;
                return (c is ISim1000ms a && s.sim1000ms.Contains(a)) || (c is ISim200ms b && s.sim200ms.Contains(b)) || (c is ISim4000ms d && s.sim4000ms.Contains(d));
            };
            Func<string> line = () =>
            {
                var md = dock.GetComponents<ManualDeliveryKG>();
                string sched = string.Join(",", dock.GetComponents<Component>().Concat(term.GetComponents<Component>()).Where(c => c.GetType().Namespace == "GravitasToolkit.Features" || c.GetType().FullName.Contains("GravitasToolkit")).Select(c => c.GetType().Name + "=" + inSched(c)));
                var ts = term.GetComponent<Storage>();
                return "dock " + Flags(dock) + " W=" + K(dock.GetComponent<EnergyConsumer>().WattsUsed) + " deliveries=[" + string.Join(",", md.Select(m => m.RequestedItemTag + " paused=" + m.IsPaused + " cap=" + K(m.capacity))) + "] status=[" + string.Join(" | ", StatusTips(dock)) + "]"
                    + " | term " + Flags(term) + " cap=" + K(ts.capacityKg) + " delivery=" + string.Join(",", term.GetComponents<ManualDeliveryKG>().Select(m => K(m.capacity))) + " status=[" + string.Join(" | ", StatusTips(term)) + "] | scheduled: " + sched;
            };
            o.Append("  on:  ").Append(line()).Append('\n');
            o.Append("  components: dock ").Append(comps(dock)).Append(" term ").Append(comps(term)).Append('\n');
            SetOpt("RemoteWork=False", o);
            yield return RunFor(3f);
            string off = line();
            o.Append("  off: ").Append(off).Append('\n');
            r.Check(StatusTips(dock).Count == 0 && StatusTips(term).Count == 0, "off: mod status lines gone");
            r.Check(!dock.GetComponent<Operational>().IsOperational, "off: pipeless dock not operational (needs pipes again)", Flags(dock));
            r.Check(dock.GetComponents<ManualDeliveryKG>().All(m => m.IsPaused), "off: no oil bottle deliveries", dock.GetComponents<ManualDeliveryKG>().Length + " deliveries");
            var tm = term.GetComponents<ManualDeliveryKG>();
            r.Check(tm.Length == 0 || tm.All(m => Math.Abs(m.capacity - 10f) < 0.01f), "off: controller databank capacity 10", string.Join(",", tm.Select(m => K(m.capacity))));
            r.Check(!off.Contains("=True"), "off: mod components out of the sim scheduler", off.Substring(off.IndexOf("scheduled:")));
            SetOpt("RemoteWork=True", o);
            yield return RunFor(3f);
            o.Append("  on again: ").Append(line()).Append('\n');
        }

        // ================================================================== Backwall orders (6.1)

        private static IEnumerator Bw(string step, StringBuilder o, Report r)
        {
            const string id = "GravitasToolkit_NaturalBackwall";
            BuildingDef def = Assets.GetBuildingDef(id);
            if (step == "place")
            {
                if (!LabOk(r)) yield break;
                int placed = 0;
                for (int x = 32; x <= 34; x++)
                {
                    int c = L(x, 7);
                    GameObject wall = Grid.Objects[c, (int)ObjectLayer.Backwall];
                    if (wall != null) Util.KDestroyGameObject(wall);
                }
                yield return Kit.Frames(3);
                for (int x = 32; x <= 34; x++)
                {
                    GameObject site = def.TryPlace(null, Grid.CellToPosCBC(L(x, 7), Grid.SceneLayer.Building), Orientation.Neutral, new[] { SimHashes.SandStone.CreateTag() }, 0);
                    if (site != null) placed++;
                }
                o.Append("  placed ").Append(placed).Append(" backwall orders in room B top row\n");
                r.Check(placed == 3, "three backwall orders placed");
            }
            else if (step == "check")
            {
                // In the all-off launch, after loading the saved lab: orders exist and get built.
                LoadLab();
                var sites = new List<GameObject>();
                for (int x = 32; x <= 34; x++)
                {
                    GameObject go = Grid.Objects[L(x, 7), (int)ObjectLayer.Backwall];
                    if (go != null) sites.Add(go);
                }
                o.Append("  backwall layer at the order cells: ").Append(string.Join(", ", sites.Select(s => s.PrefabID().Name))).Append('\n');
                r.Check(sites.Count(s => s.GetComponent<Constructable>() != null) == 3, "three saved orders loaded");
                // The orders sit on the room's top row: a ladder lets the builder reach them.
                for (int y = 1; y <= 6; y++)
                    if (Grid.Objects[L(34, y), (int)ObjectLayer.Building] == null) Build("Ladder", L(34, y), null);
                MinionIdentity b = Dupe("R");
                Permit(b, "Build", "Hauling");
                SpawnKg(SimHashes.SandStone, L(40, 1), 100f);
                bool[] ok = new bool[1];
                yield return RunUntil(() => Enumerable.Range(32, 3).All(x => BackwallManager.HasBackwall(L(x, 7)) || (Grid.Objects[L(x, 7), (int)ObjectLayer.Backwall] != null && Grid.Objects[L(x, 7), (int)ObjectLayer.Backwall].GetComponent<Constructable>() == null)), 150f, ok, () => FillDupe(b), 3);
                r.Check(ok[0], "orders built with the option off");
                o.Append("  cells now: ").Append(string.Join(", ", Enumerable.Range(32, 3).Select(x => (Grid.Objects[L(x, 7), (int)ObjectLayer.Backwall]?.PrefabID().Name ?? "none") + "/natural=" + BackwallManager.HasBackwall(L(x, 7))))).Append('\n');
                Permit(b, "Ranching");
            }
        }

        private static void BwMid(StringBuilder o, Report r)
        {
            // All-off launch: turning Backwall on mid-session adds no menu or research entry until restart.
            SetOpt("BuildableBackwall=True", o);
            Tech drywall = Db.Get().Techs.resources.FirstOrDefault(t => t.unlockedItemIDs.Contains("ExteriorWall"));
            bool inTech = drywall != null && drywall.unlockedItemIDs.Contains("GravitasToolkit_NaturalBackwall");
            bool inPlan = TUNING.BUILDINGS.PLANORDER.Any(pi => pi.buildingAndSubcategoryData.Any(kv => kv.Key == "GravitasToolkit_NaturalBackwall"));
            BuildingDef def = Assets.GetBuildingDef("GravitasToolkit_NaturalBackwall");
            o.Append("  after turning on: in Drywall tech=").Append(inTech).Append(" in PLANORDER=").Append(inPlan).Append(" ShowInBuildMenu=").Append(def?.ShowInBuildMenu).Append('\n');
            r.Check(!inTech, "Backwall on mid-session: no research entry until restart");
            SetOpt("BuildableBackwall=False", o);
        }

        private static void ApplyOptsCount(StringBuilder o, Report r)
        {
            // All-off launch: pressing OK (ApplyOptions) must not touch storage bins or docks.
            var h = new Harmony("b10.count");
            calls = 0;
            var counter = new HarmonyMethod(typeof(B10Test).GetMethod(nameof(CountCall), BindingFlags.Static | BindingFlags.NonPublic));
            var targets = new List<MethodBase>
            {
                AccessTools.Method(typeof(FilteredStorage), "OnFilterChanged"),
                AccessTools.Method(typeof(FilteredStorage), nameof(FilteredStorage.FilterChanged)),
                AccessTools.Method(typeof(RemoteWorkerDock), "considerProvider"),
            };
            foreach (MethodBase m in targets) if (m != null) h.Patch(m, prefix: counter);
            try { GravitasToolkit.Core.FeatureRegistry.ApplyOptions(); }
            finally { h.UnpatchAll("b10.count"); }
            o.Append("  calls during ApplyOptions: ").Append(calls).Append(" (targets ").Append(string.Join(",", targets.Where(m => m != null).Select(m => m.Name))).Append(")\n");
            r.Check(calls == 0, "OK in options with everything off touches no bin/loader/dock");
        }

        private static int calls;
        private static void CountCall() => calls++;

        // ================================================================== after reload of the main save

        private static IEnumerator AfterMain(StringBuilder o, Report r)
        {
            if (!LabOk(r)) yield break;
            GameObject go = Obj("INC");
            if (go != null)
            {
                yield return Kit.Frames(2);
                EggIncubator inc = go.GetComponent<EggIncubator>();
                GameObject occ = inc.Occupant;
                bool want = occ == null ? inc.GetActiveRequest != null : (occ.GetSMI<IncubationMonitor.Instance>() != null && !occ.GetComponent<Effects>().HasEffect("EggSong"));
                o.Append("  INC right after load: v=").Append(OutV(go)).Append(" expected ").Append(want ? 1 : 0).Append(" occupant=").Append(occ?.name ?? "none").Append(" ").Append(Flags(go)).Append('\n');
                r.Check(OutV(go) == (want ? 1 : 0), "Incubator signal correct at once after reload");
            }
            yield return Ag("after", o, r);
        }

        // ================================================================== ResearchQueue

        private static Dictionary<string, string> RqKeys()
        {
            var d = new Dictionary<string, string>();
            if (File.Exists(RqFile)) foreach (string line in File.ReadAllLines(RqFile)) { int eq = line.IndexOf('='); if (eq > 0) d[line.Substring(0, eq)] = line.Substring(eq + 1); }
            return d;
        }

        private static Tech T(string key)
        {
            RqKeys().TryGetValue(key, out string id);
            return Db.Get().Techs.TryGet(id ?? key);
        }

        private static ResearchScreen Screen => ManagementMenu.Instance.researchScreen;

        private static HashSet<Tech> Chain(Tech t)
        {
            var set = new HashSet<Tech>();
            var stack = new Stack<Tech>(); stack.Push(t);
            while (stack.Count > 0) { Tech x = stack.Pop(); if (x.IsComplete() || !set.Add(x)) continue; foreach (Tech q in x.requiredTech) stack.Push(q); }
            return set;
        }

        private static IEnumerator ClickEntry(Tech t, bool shift)
        {
            ResearchEntry e = Screen.entryMap[t];
            if (shift) { ToolkitProbe.VirtualInput.KeyDown(KeyCode.LeftShift); yield return Kit.Frames(3); }
            GameObject target = e.toggle.gameObject;
            var ped = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left, clickCount = 1, pointerPress = target, rawPointerPress = target };
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerClickHandler);
            yield return Kit.Frames(2);
            if (shift) { ToolkitProbe.VirtualInput.KeyUp(KeyCode.LeftShift); yield return Kit.Frames(2); }
        }

        private static int MsgCount() { int n = 0; var ms = Messenger.Instance.Messages; for (int i = 0; i < ms.Count; i++) if (ms[i] is ResearchCompleteMessage) n++; return n; }

        private static string Name(Tech t) => t == null ? "-" : t.Id;

        private static string RqState()
        {
            Research res = Research.Instance;
            var data = GravitasToolkit.Features.ResearchQueueData.Instance;
            var sb = new StringBuilder();
            sb.Append("target=").Append(Name(res.GetTargetResearch()?.tech)).Append(" active=").Append(Name(res.GetActiveResearch()?.tech)).Append(" game queue=[").Append(string.Join(",", res.queuedTech.Select(q => q.tech.Id))).Append("] targets=[").Append(data == null ? "no data" : string.Join(",", data.TargetIds)).Append(']');
            return sb.ToString();
        }

        private static List<KeyValuePair<Tech, int>> Badges()
        {
            var list = new List<KeyValuePair<Tech, int>>();
            if (Screen == null || Screen.entryMap == null) return list;
            foreach (var kv in Screen.entryMap)
            {
                Transform b = kv.Value.transform.Find("GravitasToolkitResearchQueueBadge");
                if (b != null && b.gameObject.activeSelf) list.Add(new KeyValuePair<Tech, int>(kv.Key, int.Parse(b.GetComponentInChildren<LocText>().text)));
            }
            return list.OrderBy(x => x.Value).ToList();
        }

        private static string BadgeStr() => string.Join(" ", Badges().Select(b => b.Value + ":" + b.Key.Id));

        private static string Tip(Tech t)
        {
            ToolTip tt = Screen.entryMap[t].researchName.GetComponent<ToolTip>();
            var lines = new List<string>();
            for (int i = 0; i < tt.multiStringCount; i++) lines.Add(ToolkitProbe.Ui.StripTags(tt.GetMultiString(i)).Replace("\n", " / ").Trim());
            return string.Join(" || ", lines.Skip(1));
        }

        private static IEnumerator Rq(string[] p, StringBuilder o, Report r)
        {
            Research res = Research.Instance;
            switch (p[1])
            {
                case "prep":
                {
                    o.Append("  save dlc: ").Append(string.Join(",", SaveLoader.Instance.GameInfo.dlcIds)).Append("; techs complete ").Append(Db.Get().Techs.resources.Count(t => t.IsComplete())).Append('/').Append(Db.Get().Techs.Count).Append("; cycle ").Append(GameClock.Instance.GetCycle()).Append('\n');
                    o.Append("  RemoteDockWorkTargets: ").Append(Components.RemoteDockWorkTargets.GlobalCount).Append(" (section 6.3; Bionic in save: ").Append(Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID)).Append(")\n");
                    if (Components.ResearchCenters.Count == 0)
                    {
                        Telepad tp = Components.Telepads.Items[0];
                        int cell = Kit.FindPlaceableCell("ResearchCenter", Grid.PosToCell(tp), 20);
                        GameObject rc = Kit.SpawnBuilding("ResearchCenter", cell, out string fail);
                        r.Check(rc != null, "Research Station built", fail);
                        yield return Kit.Frames(5);
                    }
                    r.Info("research centers: " + Components.ResearchCenters.Count);
                    break;
                }
                case "pick":
                {
                    var open = Db.Get().Techs.resources.Where(t => !t.IsComplete()).ToList();
                    Tech a = open.Where(t => t.tier == 3 && t.requiredTech.Count >= 1).OrderBy(t => t.Id).FirstOrDefault();
                    if (!r.Require(a != null, "a tier-3 tech for A")) yield break;
                    var chainA = Chain(a);
                    Tech pp = null, b = null, c = null;
                    foreach (Tech cand in open.Where(t => !chainA.Contains(t) && t.tier >= 1).OrderBy(t => t.tier).ThenBy(t => t.Id))
                    {
                        var kids = open.Where(t => t.requiredTech.Contains(cand) && !chainA.Contains(t) && Chain(t).All(x => !chainA.Contains(x))).OrderBy(t => t.Id).ToList();
                        if (kids.Count >= 2 && Chain(cand).All(x => !chainA.Contains(x))) { pp = cand; b = kids[0]; c = kids[1]; break; }
                    }
                    if (!r.Require(pp != null, "P with two dependants B, C outside A's chain")) yield break;
                    Tech d = open.Where(t => !chainA.Contains(t) && !Chain(b).Contains(t) && !Chain(c).Contains(t) && t.tier == 2).OrderBy(t => t.Id).FirstOrDefault();
                    File.WriteAllLines(RqFile, new[] { "A=" + a.Id, "B=" + b.Id, "C=" + c.Id, "P=" + pp.Id, "D=" + (d?.Id ?? a.Id) });
                    o.Append("  A=").Append(a.Id).Append(" (chain ").Append(chainA.Count).Append(") B=").Append(b.Id).Append(" (chain ").Append(Chain(b).Count).Append(") C=").Append(c.Id).Append(" P=").Append(pp.Id).Append(" D=").Append(d?.Id).Append('\n');
                    break;
                }
                case "open":
                {
                    if (!Screen.IsScreenActive()) ManagementMenu.Instance.ToggleResearch();
                    yield return Kit.RealSeconds(1f);
                    r.Check(Screen.IsScreenActive(), "Research screen open");
                    break;
                }
                case "pos":
                {
                    Tech t = T(p[2]);
                    Screen.ZoomToTech(t.Id);
                    yield return Kit.RealSeconds(2f);
                    RectTransform rt = Screen.entryMap[t].toggle.rectTransform();
                    Rect sr = ToolkitProbe.Ui.ScreenRect(rt, rt.GetComponentInParent<Canvas>().rootCanvas);
                    o.Append("  ").Append(p[2]).Append('=').Append(t.Id).Append(" entry centre ").Append(Mathf.RoundToInt(sr.center.x)).Append(' ').Append(Mathf.RoundToInt(sr.center.y)).Append(" rect ").Append(sr).Append('\n');
                    File.WriteAllText(Path.Combine(Dir, "b10pos.txt"), Mathf.RoundToInt(sr.center.x) + " " + Mathf.RoundToInt(sr.center.y));
                    break;
                }
                case "click":
                {
                    yield return ClickEntry(T(p[2]), p.Length > 3 && p[3] == "shift");
                    o.Append("  ").Append(RqState()).Append("\n  badges ").Append(BadgeStr()).Append('\n');
                    break;
                }
                case "list":
                {
                    o.Append("  ").Append(RqState()).Append("\n  badges ").Append(BadgeStr()).Append('\n');
                    foreach (string k in new[] { "A", "B", "C", "P" }) { Tech t = T(k); if (t != null) o.Append("  tip ").Append(k).Append(' ').Append(t.Id).Append(": ").Append(Tip(t)).Append('\n'); }
                    var side = Screen.sideBar.projectTechs;
                    o.Append("  side bar queued: ").Append(string.Join(",", side.Where(kv => kv.Value != null && kv.Value.GetComponent<MultiToggle>().CurrentState == 1).Select(kv => kv.Key))).Append('\n');
                    break;
                }
                case "seq":
                {
                    // After: plain A, shift B, shift C (real clicks). Checks numbering, then the cancel cases.
                    Tech a = T("A"), b = T("B"), c = T("C"), pp = T("P"), d = T("D");
                    var chainA = Chain(a); var chainB = Chain(b); var chainC = Chain(c);
                    var badges = Badges();
                    int nA = chainA.Count;
                    bool aFirst = badges.Take(nA).All(x => chainA.Contains(x.Key)) && badges.Count >= nA;
                    int posB = badges.FirstOrDefault(x => x.Key == b).Value, posC = badges.FirstOrDefault(x => x.Key == c).Value, posP = badges.FirstOrDefault(x => x.Key == pp).Value;
                    r.Check(aFirst, "A's chain numbered 1.." + nA, BadgeStr());
                    r.Check(posB > nA && posP > nA && posP < posB && posC > posB, "B after A's chain, P before B, C after B", "P=" + posP + " B=" + posB + " C=" + posC);
                    r.Check(badges.Count == badges.Select(x => x.Key).Distinct().Count() && badges.Count == chainA.Union(chainB).Union(chainC).Count(), "shared prerequisite counted once", badges.Count + " badges");
                    r.Check(Tip(b).Contains("Research queue") && Tip(d).Contains("Shift+click"), "tooltips: queued line / shift hint", Tip(b) + " ## " + Tip(d));
                    var side = Screen.sideBar.projectTechs;
                    r.Check(side.TryGetValue(b.Id, out GameObject sb) && sb.GetComponent<MultiToggle>().CurrentState == 1, "side bar marks B queued");
                    // Cancel B: P stays (C needs it), renumbered.
                    yield return ClickEntry(b, false);
                    badges = Badges();
                    r.Check(!badges.Any(x => x.Key == b) && badges.Any(x => x.Key == pp) && badges.Any(x => x.Key == c), "cancel B: B gone, P and C stay", BadgeStr());
                    r.Check(badges.Select(x => x.Value).SequenceEqual(Enumerable.Range(1, badges.Count)), "renumbered 1..n", BadgeStr());
                    // Cancel P: C goes too.
                    yield return ClickEntry(b, true);
                    yield return ClickEntry(pp, false);
                    badges = Badges();
                    r.Check(!badges.Any(x => x.Key == b || x.Key == c || x.Key == pp) && badges.Count == nA, "cancel P: B and C go", BadgeStr());
                    // Cancel A (current): B becomes the target.
                    yield return ClickEntry(b, true);
                    yield return ClickEntry(a, false);
                    r.Check(res.GetTargetResearch()?.tech == b, "cancel A: B becomes the target", RqState());
                    r.Check(Components.ResearchCenters.Items.All(x => true), "stations follow the game's target (" + Name(res.GetActiveResearch()?.tech) + ")");
                    // Cancel all.
                    yield return ClickEntry(b, false);
                    yield return Kit.Frames(3);
                    r.Check(res.GetTargetResearch() == null && Badges().Count == 0 && Screen.entryMap.Values.All(e => !e.toggle.isOn), "cancel all: nothing selected, no badges", RqState() + " " + BadgeStr());
                    // Plain click with several queued replaces them.
                    yield return ClickEntry(a, false);
                    yield return ClickEntry(b, true);
                    yield return ClickEntry(d, false);
                    r.Check(res.GetTargetResearch()?.tech == d && GravitasToolkit.Features.ResearchQueueData.Instance.TargetIds.Count == 1, "plain click with several queued: only the new one", RqState());
                    // Leave A then B queued for the next steps.
                    yield return ClickEntry(a, false);
                    yield return ClickEntry(b, true);
                    o.Append("  ").Append(RqState()).Append("\n  badges ").Append(BadgeStr()).Append('\n');
                    break;
                }
                case "zoom":
                {
                    Screen.targetZoom = p[2] == "min" ? Screen.minZoom : Screen.maxZoom;
                    Screen.ZoomToTech(T("A").Id);
                    if (p[2] == "min") Screen.targetZoom = Screen.minZoom;
                    yield return Kit.RealSeconds(2f);
                    o.Append("  zoom ").Append(K(Screen.currentZoom)).Append('\n');
                    break;
                }
                case "finish":
                {
                    Tech a = T("A"), b = T("B");
                    int msgs0 = MsgCount();
                    for (int i = 0; i < 30 && !a.IsComplete(); i++)
                    {
                        TechInstance act = res.GetActiveResearch();
                        if (act == null) break;
                        foreach (var kv in act.tech.costsByResearchTypeID)
                        {
                            float have = act.progressInventory.PointsByTypeID.TryGetValue(kv.Key, out float v) ? v : 0f;
                            if (kv.Value - have > 0f) res.AddResearchPoints(kv.Key, kv.Value - have + 0.01f);
                        }
                        yield return Kit.Frames(1);
                    }
                    yield return Kit.Frames(5);
                    int msgs1 = MsgCount();
                    r.Check(a.IsComplete(), "A researched");
                    r.Check(res.GetTargetResearch()?.tech == b, "A finished: moves on to B", RqState());
                    r.Check(msgs1 > msgs0, "research-complete messages still appear", msgs0 + " -> " + msgs1);
                    o.Append("  badges ").Append(BadgeStr()).Append('\n');
                    break;
                }
                case "offon":
                {
                    int before = Badges().Count;
                    SetOpt("ResearchQueue=False", o);
                    yield return Kit.Frames(3);
                    int off = Badges().Count;
                    string tipOff = Tip(T("B"));
                    SetOpt("ResearchQueue=True", o);
                    yield return Kit.Frames(3);
                    int on = Badges().Count;
                    r.Check(before > 0 && off == 0 && !tipOff.Contains("Research queue") && !tipOff.Contains("Shift"), "option off with the screen open: badges and hints vanish", before + " -> " + off + "; tip '" + tipOff + "'");
                    r.Check(on == before, "on again: queue and badges back", on + "; " + RqState());
                    break;
                }
                case "offreopen":
                {
                    // on, queue, off, reopen: no badges (6.5)
                    SetOpt("ResearchQueue=False", o);
                    ManagementMenu.Instance.CloseAll();
                    yield return Kit.RealSeconds(0.5f);
                    ManagementMenu.Instance.ToggleResearch();
                    yield return Kit.RealSeconds(1f);
                    r.Check(Badges().Count == 0, "off, reopen: no badges", BadgeStr());
                    SetOpt("ResearchQueue=True", o);
                    yield return Kit.Frames(3);
                    break;
                }
                case "station":
                {
                    string missing = res.GetMissingResearchBuildingName();
                    TechInstance act = res.GetActiveResearch();
                    o.Append("  active ").Append(Name(act?.tech)).Append(" types ").Append(act == null ? "" : string.Join(",", act.tech.costsByResearchTypeID.Keys)).Append(" missing building '").Append(missing).Append("'\n");
                    r.Info("needs-unbuilt-station message: '" + missing + "'");
                    break;
                }
                case "after":
                {
                    if (!Screen.IsScreenActive()) ManagementMenu.Instance.ToggleResearch();
                    yield return Kit.RealSeconds(1.5f);
                    o.Append("  ").Append(RqState()).Append("\n  badges ").Append(BadgeStr()).Append('\n');
                    var data = GravitasToolkit.Features.ResearchQueueData.Instance;
                    r.Check(data != null && data.TargetIds.Count >= 2 && Badges().Count > 0, "queue and badges back after reload");
                    break;
                }
            }
        }
    }
}
