// Batch 8 (2026-11-18): BottleTransport (sweepers/loaders/rails carry bottles and canisters) and the Conveyor Loader
// delivery question (Automatable "Allow Manual Use"). arg: ';'-separated steps. Cells are lab-relative x,y.
// Lab 64x12 carved in granite, drywall + air (B7 recipe): room 1 x1..30 y1..4 = gas line (Canister Filler -> sweeper A1 ->
// loader LG -> rail -> Conveyor Chute -> sweeper A2 -> Canister Emptier); room 2 x1..30 y6..10 = liquid line (Bottle Filler ->
// A3 -> loader LL -> rail -> Conveyor Receptacle -> A4 -> Bottle Emptier); room 3 x32..62 y1..4 = loader delivery bay (Job 2);
// room 4 x32..62 y6..10 = Duplicant parking. State in %TEMP%\ToolkitProbe\b8lab.txt, objects in b8obj.txt.
//   find | carve | dupes | run:<s> | opt:<Prop>=<v> | save:<name> | where
//   j1:setup | j1:check | j1:chain:<g|l>[:<maxGameS>] | j1:railshot:<g|l> | j1:safety | j1:off | j1:dupe | j1:state | j1:stop
//   j2:setup | j2:auto[:<s>] | j2:loader:<s>:<topup>:<on|off>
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
    public static class B8Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static string StateFile => Path.Combine(Dir, "b8lab.txt");
        private static string ObjFile => Path.Combine(Dir, "b8obj.txt");
        private static string SaveDir => Kit.SaveDir;
        private const int W = 64, H = 12;
        private static int ox, oy, world;
        private static string[] dupeNames = new string[0];

        private static readonly int[][] Interiors =
        {
            new[] { 1, 1, 30, 4 }, new[] { 1, 6, 30, 10 }, new[] { 32, 1, 62, 4 }, new[] { 32, 6, 62, 10 },
        };

        private static Tag O2 => SimHashes.Oxygen.CreateTag();
        private static Tag H2O => SimHashes.Water.CreateTag();

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B8 " + arg, o);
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
                    case "dupes": e = Dupes(o); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "opt": SetOpt(p[1], o); break;
                    case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                    case "where": o.Append("  lab origin ").Append(ox).Append(',').Append(oy).Append(" world ").Append(world).Append(" dupes ").Append(string.Join("|", dupeNames)).Append('\n'); break;
                    case "j1": e = J1(p, o, r); break;
                    case "j2": e = J2(p, o, r); break;
                    default: o.Append("  unknown step\n"); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        // ================================================================== lab, state, helpers (from B7Test)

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

        private static int L(int x, int y) => Grid.XYToCell(ox + x, oy + y);
        private static string XY(int cell) { Grid.CellToXY(cell, out int x, out int y); return (x - ox) + "," + (y - oy); }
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
                dupeNames = std.Where(m => m.GetMyWorldId() == w).OrderBy(m => m.GetProperName()).Take(2).Select(m => m.GetProperName()).ToArray();
                SaveState();
                File.WriteAllText(ObjFile, "");
                o.Append("  lab origin ").Append(ox).Append(',').Append(oy).Append(" world ").Append(w).Append(" (").Append(tried).Append(" revealed) dupes ").Append(string.Join("|", dupeNames)).Append('\n');
                r.Check(dupeNames.Length == 2, "two standard Duplicants on the lab world");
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
            // Space-zone trap (B7): drywall behind every open cell, then air again.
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
            o.Append("  air at 5,2: ").Append(Grid.Element[L(5, 2)].id).Append(' ').Append(K(Grid.Mass[L(5, 2)])).Append(" kg; deleted ").Append(deleted).Append(" loose objects\n");
            r.Check(Grid.Solid[L(0, 0)] && Grid.Solid[L(31, 2)] && Grid.Solid[L(10, 5)] && !Grid.Solid[L(5, 1)] && !Grid.Solid[L(50, 2)] && !Grid.Solid[L(5, 7)] && !Grid.Solid[L(50, 8)], "lab carved");
            CameraController.Instance.SnapTo(new Vector3(ox + W / 2, oy + H / 2, CameraController.Instance.transform.position.z), 22f);
        }

        private static MinionIdentity Dupe(int i) => Kit.Dupes().First(m => m.GetProperName() == dupeNames[i]);

        // Duplicant 0: Job 2 bay; Duplicant 1: parking (room 4), brought into room 1 by j1:dupe.
        private static IEnumerator Dupes(StringBuilder o)
        {
            yield return PutDupe(0, L(60, 1), o);
            yield return PutDupe(1, L(50, 6), o);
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
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Dig, false);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Build, false);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Hauling, true);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Storage, true);
            cc.SetPermittedByUser(Db.Get().ChoreGroups.Basekeeping, true);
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
            if (!def.IsValidPlaceLocation(null, cell, orient, out string why)) o.Append("  cannot place ").Append(id).Append(" at ").Append(XY(cell)).Append(": ").Append(why).Append('\n');
            Tag[] mats = def.DefaultElements().ToArray();
            if (mats.Length > 0 && mats[0] == SimHashes.SolidViscoGel.CreateTag()) mats[0] = SimHashes.Polypropylene.CreateTag();
            GameObject go = def.Build(cell, orient, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            o.Append("  built ").Append(id).Append(go == null ? " FAILED" : " at " + XY(cell)).Append('\n');
            return go;
        }

        private static GameObject Ensure(string key, string id, int x, int y, StringBuilder o)
        {
            GameObject go = Obj(key);
            if (go == null) { go = Build(id, L(x, y), o); Put(key, go); }
            return go;
        }

        private static GameObject SpawnKg(SimHashes el, int cell, float kg) =>
            ElementLoader.FindElementByHash(el).substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);

        /// <summary>A loose canister or bottle as the game makes them (the Storage drop path).</summary>
        private static Pickupable Chunk(SimHashes el, int cell, float kg)
        {
            Element e = ElementLoader.FindElementByHash(el);
            Vector3 pos = Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore);
            SubstanceChunk c = e.IsGas ? GasSourceManager.Instance.CreateChunk(e, kg, 293f, byte.MaxValue, 0, pos) : LiquidSourceManager.Instance.CreateChunk(e, kg, 293f, byte.MaxValue, 0, pos);
            return c.GetComponent<Pickupable>();
        }

        private static List<Pickupable> Loose(int x0, int y0, int x1, int y1, Tag? prefab = null)
        {
            var list = new List<Pickupable>();
            foreach (Pickupable pk in Components.Pickupables.Items)
            {
                if (pk == null || pk.storage != null || pk.GetComponent<MinionIdentity>() != null) continue;
                if (pk.KPrefabID.HasTag(GameTags.Stored)) continue; // on a rail
                int cell = Grid.PosToCell(pk);
                if (!InLab(cell) || !InArea(cell, x0, y0, x1, y1)) continue;
                if (prefab != null && pk.PrefabID() != prefab.Value) continue;
                list.Add(pk);
            }
            return list;
        }

        private static string Item(Pickupable pk) => pk == null ? "-" : pk.PrefabID().Name + " " + K(pk.PrimaryElement.Mass) + "kg@" + XY(Grid.PosToCell(pk));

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

        private static List<int> PathCells(int fromCell, int toCell)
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

        private static FilteredStorage FS(GameObject go) => go.GetComponent<SolidConduitInbox>().filteredStorage;

        private static string Contents(GameObject go)
        {
            if (go == null) return "missing";
            Storage st = go.GetComponent<Storage>();
            return K(st.MassStored()) + " kg [" + string.Join(", ", st.items.Where(i => i != null).Select(i => i.PrefabID().Name + " " + K(i.GetComponent<PrimaryElement>().Mass))) + "]";
        }

        // ================================================================== Job 1: BottleTransport

        // Per line: (filler, arm1, loader, arm2, emptier, end building, room y offset, element)
        private sealed class LineDef
        {
            public string Key, FillerId, EmptierId, EndId;
            public int Dy;
            public SimHashes El;
            public string P(string what) => what + Key; // object key
        }

        private static readonly LineDef Gas = new LineDef { Key = "g", FillerId = "GasBottler", EmptierId = "BottleEmptierGas", EndId = "SolidVent", Dy = 0, El = SimHashes.Oxygen };
        private static readonly LineDef Liq = new LineDef { Key = "l", FillerId = "LiquidBottler", EmptierId = "BottleEmptier", EndId = "SolidConduitOutbox", Dy = 5, El = SimHashes.Water };
        private static LineDef Ln(string k) => k == "l" ? Liq : Gas;

        private static List<int> RailCells(LineDef d) => Line(9, 1 + d.Dy, 20, 1 + d.Dy);

        private static List<string> RailItems(LineDef d, out float maxMass)
        {
            maxMass = 0f;
            var list = new List<string>();
            SolidConduitFlow f = Game.Instance.solidConduitFlow;
            foreach (int c in RailCells(d))
            {
                SolidConduitFlow.ConduitContents cc = f.GetContents(c);
                if (!cc.pickupableHandle.IsValid()) continue;
                Pickupable pk = f.GetPickupable(cc.pickupableHandle);
                if (pk == null) continue;
                maxMass = Mathf.Max(maxMass, pk.PrimaryElement.Mass);
                list.Add(pk.PrefabID().Name + " " + K(pk.PrimaryElement.Mass) + "@" + XY(c));
            }
            return list;
        }

        private static void Pump(LineDef d)
        {
            GameObject fl = Obj(d.P("F"));
            if (fl == null) return;
            int cell = fl.GetComponent<Building>().GetUtilityInputCell();
            if (d.El == SimHashes.Oxygen) Game.Instance.gasConduitFlow.AddElement(cell, SimHashes.Oxygen, 1f, 293f, byte.MaxValue, 0);
            else Game.Instance.liquidConduitFlow.AddElement(cell, SimHashes.Water, 10f, 293f, byte.MaxValue, 0);
        }

        private static IEnumerator SetupLine(LineDef d, StringBuilder o, Report r)
        {
            int y = 1 + d.Dy, top = 4 + d.Dy;
            Tag el = d.El.CreateTag();
            DiscoveredResources.Instance.Discover(el, d.El == SimHashes.Oxygen ? GameTags.Breathable : GameTags.Liquid);
            GameObject fl = Ensure(d.P("F"), d.FillerId, 3, y, o);
            GameObject a1 = Ensure(d.P("A1"), "SolidTransferArm", 6, top, o);
            GameObject ld = Ensure(d.P("LD"), "SolidConduitInbox", 9, y, o);
            GameObject a2 = Ensure(d.P("A2"), "SolidTransferArm", 23, top, o);
            GameObject em = Ensure(d.P("EM"), d.EmptierId, 24, y, o);
            GameObject end = Ensure(d.P("END"), d.EndId, 20, y, o);
            GameObject g1 = Ensure(d.P("G1"), "DevGenerator", 1, top, o);
            GameObject g2 = Ensure(d.P("G2"), "DevGenerator", 9, top, o);
            GameObject g3 = Ensure(d.P("G3"), "DevGenerator", 27, top, o);
            yield return Kit.Frames(3);
            fl.GetComponent<Bottler>().UserMaxCapacity = d.El == SimHashes.Oxygen ? 25f : 50f;
            int fin = fl.GetComponent<Building>().GetUtilityInputCell();
            CameraController.Instance.SnapTo(new Vector3(ox + 4, oy + y + 1, CameraController.Instance.transform.position.z), 8f);
            yield return Kit.Frames(5);
            if (Grid.Objects[fin, d.El == SimHashes.Oxygen ? (int)ObjectLayer.GasConduit : (int)ObjectLayer.LiquidConduit] == null)
                yield return Kit.DragUtility(d.El == SimHashes.Oxygen ? "GasConduit" : "LiquidConduit", new List<int> { fin, Grid.CellAbove(fin) });
            if (Grid.Objects[L(14, y), (int)ObjectLayer.SolidConduit] == null) yield return DragAt("SolidConduit", RailCells(d));
            if (Grid.Objects[L(3, top), (int)ObjectLayer.Wire] == null) yield return DragAt("Wire", PathCells(L(1, top), a1.GetComponent<Building>().GetPowerInputCell()));
            if (Grid.Objects[L(9, top - 1), (int)ObjectLayer.Wire] == null) yield return DragAt("Wire", PathCells(L(9, top), ld.GetComponent<Building>().GetPowerInputCell()));
            if (Grid.Objects[L(26, top), (int)ObjectLayer.Wire] == null) yield return DragAt("Wire", PathCells(L(27, top), a2.GetComponent<Building>().GetPowerInputCell()));
            yield return Kit.Frames(5);
            ld.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { el });
            em.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { el });
            fl.GetComponent<BottlerAutoDropper>().SetAutoDrop(true);
            FS(ld).FilterChanged();
            yield return RunFor(2f);
            o.Append("  ").Append(d.Key).Append(": filler autoDrop=").Append(fl.GetComponent<BottlerAutoDropper>().autoDrop).Append(" A1 ").Append(Flags(a1)).Append(" | A2 ").Append(Flags(a2))
                .Append("\n     loader ").Append(Flags(ld)).Append(" status=[").Append(Status(ld)).Append("] filters=").Append(string.Join(",", ld.GetComponent<TreeFilterable>().GetTags()))
                .Append(" request=").Append(FS(ld).fetchList != null).Append(" automationOnly=").Append(ld.GetComponent<Automatable>().GetAutomationOnly())
                .Append("\n     emptier ").Append(Flags(em)).Append(" filters=").Append(string.Join(",", em.GetComponent<TreeFilterable>().GetTags())).Append(" state=").Append(em.GetComponent<BottleEmptier>().smi.GetCurrentState().name).Append('\n');
            r.Check(a1.GetComponent<Operational>().IsOperational && a2.GetComponent<Operational>().IsOperational, d.Key + ": both sweepers operational");
            r.Check(ld.GetComponent<Operational>().IsOperational && FS(ld).fetchList != null, d.Key + ": loader operational and requesting " + el);
        }

        private static IEnumerator J1(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "setup":
                {
                    GravitasToolkit.Core.Feature f = Kit.Feature("BottleTransport");
                    r.Check(f != null && f.Active && !f.Broken, "BottleTransport active", "wanted=" + f?.Wanted + " broken=" + f?.Broken);
                    yield return SetupLine(Gas, o, r);
                    yield return SetupLine(Liq, o, r);
                    break;
                }
                case "check":
                {
                    r.Check(Assets.IsTagSolidTransferArmConveyable(O2) && Assets.IsTagSolidTransferArmConveyable(H2O), "Oxygen and Water chunks are sweeper-conveyable");
                    o.Append("  conveyable: Oxygen=").Append(Assets.IsTagSolidTransferArmConveyable(O2)).Append(" Water=").Append(Assets.IsTagSolidTransferArmConveyable(H2O))
                        .Append(" CarbonDioxide=").Append(Assets.IsTagSolidTransferArmConveyable(SimHashes.CarbonDioxide.CreateTag()))
                        .Append(" DirtyWater=").Append(Assets.IsTagSolidTransferArmConveyable(SimHashes.DirtyWater.CreateTag()))
                        .Append(" MoltenIron=").Append(Assets.IsTagSolidTransferArmConveyable(SimHashes.MoltenIron.CreateTag())).Append('\n');
                    GameObject ld = Obj("LDg");
                    Storage st = ld.GetComponent<Storage>();
                    o.Append("  loader storageFilters: ").Append(string.Join(",", st.storageFilters.Select(t => t.Name))).Append('\n');
                    o.Append("  loader forbidden: ").Append(FS(ld).forbiddenTags == null ? "none" : string.Join(",", FS(ld).forbiddenTags.Select(t => t.Name))).Append('\n');
                    r.Check(st.storageFilters.Contains(GameTags.Liquid) && st.storageFilters.Contains(GameTags.Breathable) && st.storageFilters.Contains(GameTags.Unbreathable), "loader filter has liquid and gas categories");
                    r.Check(FS(ld).forbiddenTags != null && FS(ld).forbiddenTags.Contains(GameTags.GasSource) && FS(ld).forbiddenTags.Contains(GameTags.LiquidSource), "loader request forbids filler/pump containers");
                    var railOptions = DiscoveredResources.Instance.GetDiscoveredResourcesFromTagSet(Filterable.filterableCategories);
                    bool railO2 = railOptions.Values.Any(s => s.Contains(O2)), railH2O = railOptions.Values.Any(s => s.Contains(H2O));
                    o.Append("  rail filter/sensor options include Oxygen=").Append(railO2).Append(" Water=").Append(railH2O).Append('\n');
                    // Side screen: open the loader's filter screen and list the category rows.
                    Kit.Focus(ld, 10f);
                    Kit.Select(ld);
                    yield return Kit.Frames(10);
                    var tfs = Kit.SideScreen<TreeFilterableSideScreen>();
                    if (tfs != null) o.Append("  loader side screen texts: ").Append(string.Join(" | ", Kit.Texts(tfs.gameObject).Take(40))).Append('\n');
                    break;
                }
                case "chain":
                {
                    LineDef d = Ln(p[2]);
                    float maxSec = p.Length > 3 ? F(p[3]) : 150f;
                    int y = 1 + d.Dy;
                    Tag el = d.El.CreateTag();
                    GameObject fl = Obj(d.P("F")), a1 = Obj(d.P("A1")), ld = Obj(d.P("LD")), a2 = Obj(d.P("A2")), em = Obj(d.P("EM")), end = Obj(d.P("END"));
                    Storage ldSt = ld.GetComponent<Storage>(), emSt = em.GetComponent<Storage>();
                    Storage endSt = end.GetComponent<Storage>();
                    var ev = new StringBuilder();
                    bool sawDrop = false, sawA1 = false, sawLoader = false, sawRail = false, sawEnd = false, sawA2 = false, sawEm = false, sawEmit = false;
                    float maxRail = 0f, emMax = 0f, emLast = 0f, t0 = Now;
                    var seen = new HashSet<Pickupable>();
                    Chore last1 = null, last2 = null;
                    ChoreDriver d1 = a1.GetComponent<ChoreDriver>(), d2 = a2.GetComponent<ChoreDriver>();
                    Func<string> T = () => " t=" + K(Now - t0);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => sawEmit, maxSec, ok, () =>
                    {
                        Pump(d);
                        foreach (Pickupable pk in Loose(1, y, 8, y + 3, el))
                            if (seen.Add(pk)) { sawDrop = true; ev.Append(T()).Append(" drop ").Append(Item(pk)).Append(" srcTag=").Append(pk.KPrefabID.HasTag(GameTags.GasSource) || pk.KPrefabID.HasTag(GameTags.LiquidSource)).Append('\n'); }
                        Chore c1 = d1.GetCurrentChore();
                        if (c1 != last1 && c1 is FetchAreaChore f1) { sawA1 = true; ev.Append(T()).Append(" A1 takes ").Append(string.Join(",", f1.smi.fetchables.Select(Item))).Append(" -> ").Append(f1.smi.deliveries.Count > 0 ? f1.smi.deliveries[0].destination.name : "?").Append('\n'); }
                        last1 = c1;
                        if (!sawLoader && ldSt.MassStored() > 0f) { sawLoader = true; ev.Append(T()).Append(" loader holds ").Append(Contents(ld)).Append('\n'); }
                        var rail = RailItems(d, out float mx);
                        if (rail.Count > 0 && !sawRail) { sawRail = true; ev.Append(T()).Append(" rail: ").Append(string.Join(", ", rail)).Append('\n'); }
                        maxRail = Mathf.Max(maxRail, mx);
                        if (!sawEnd)
                        {
                            var atEnd = d.EndId == "SolidVent" ? Loose(18, y, 22, y + 3, el) : null;
                            if ((atEnd != null && atEnd.Count > 0) || (atEnd == null && endSt.MassStored() > 0f)) { sawEnd = true; ev.Append(T()).Append(" end ").Append(d.EndId).Append(": ").Append(atEnd != null ? string.Join(",", atEnd.Select(Item)) : Contents(end)).Append('\n'); }
                        }
                        Chore c2 = d2.GetCurrentChore();
                        if (c2 != last2 && c2 is FetchAreaChore f2) { sawA2 = true; ev.Append(T()).Append(" A2 takes ").Append(string.Join(",", f2.smi.fetchables.Select(x => Item(x) + (x.storage != null ? " (from " + x.storage.name + ")" : "")))).Append(" -> ").Append(f2.smi.deliveries.Count > 0 ? f2.smi.deliveries[0].destination.name : "?").Append('\n'); }
                        last2 = c2;
                        float em1 = emSt.MassStored();
                        if (em1 > 0f && !sawEm) { sawEm = true; ev.Append(T()).Append(" emptier holds ").Append(Contents(em)).Append('\n'); }
                        if (sawEm && em1 < emLast - 0.01f && !sawEmit) { sawEmit = true; ev.Append(T()).Append(" emptier emptying: ").Append(K(emLast)).Append(" -> ").Append(K(em1)).Append(" state=").Append(em.GetComponent<BottleEmptier>().smi.GetCurrentState().name).Append('\n'); }
                        emMax = Mathf.Max(emMax, em1);
                        emLast = em1;
                    });
                    o.Append(ev);
                    o.Append("  SUMMARY ").Append(d.Key).Append(": ").Append(K(Now - t0)).Append(" game s; max packet on rail ").Append(K(maxRail)).Append(" kg; loader ").Append(Contents(ld)).Append("; emptier ").Append(Contents(em)).Append('\n');
                    r.Check(sawDrop, d.Key + ": filler dropped a full container");
                    r.Check(sawA1, d.Key + ": sweeper picked up the dropped container");
                    r.Check(sawLoader, d.Key + ": loader received it");
                    r.Check(sawRail && maxRail <= 20.01f, d.Key + ": rail carried it in packets <= 20 kg", K(maxRail));
                    r.Check(sawEnd, d.Key + ": arrived at the " + d.EndId);
                    r.Check(sawA2, d.Key + ": second sweeper carried it to the emptier");
                    r.Check(sawEm && sawEmit, d.Key + ": emptier received it and is emptying");
                    break;
                }
                case "railshot":
                {
                    LineDef d = Ln(p[2]);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => RailItems(d, out _).Count >= 2, 90f, ok, () => Pump(d));
                    var rail = RailItems(d, out _);
                    o.Append("  rail: ").Append(string.Join(", ", rail)).Append('\n');
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(new Vector3(ox + 14.5f, oy + 1 + d.Dy + 1.5f, CameraController.Instance.transform.position.z), 5f);
                    yield return Kit.Frames(8);
                    Vector3 a = Kit.ScreenOf(Grid.CellToPosCCC(L(9, 1 + d.Dy), Grid.SceneLayer.Front)), b = Kit.ScreenOf(Grid.CellToPosCCC(L(20, 1 + d.Dy), Grid.SceneLayer.Front));
                    o.Append("  screen: rail start ").Append(K(a.x)).Append(',').Append(K(a.y)).Append(" end ").Append(K(b.x)).Append(',').Append(K(b.y)).Append('\n');
                    r.Check(ok[0], d.Key + ": items on the rail for the screenshot");
                    break;
                }
                case "safety":
                {
                    // Filler holding a full canister (auto-drop off) next to a requesting loader, and a loose canister beside it.
                    GameObject fl = Obj("Fg"), a1 = Obj("A1g"), ld = Obj("LDg"), a2 = Obj("A2g"), em = Obj("EMg");
                    Bottler b = fl.GetComponent<Bottler>();
                    BottlerAutoDropper dr = fl.GetComponent<BottlerAutoDropper>();
                    dr.SetAutoDrop(false);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => b.smi.IsInsideState(b.smi.sm.operational.ready), 90f, ok, () => Pump(Gas));
                    r.Check(ok[0], "filler is holding a full canister (ready)");
                    foreach (Pickupable pk in Loose(1, 1, 8, 4, O2)) Util.KDestroyGameObject(pk.gameObject);
                    // Room for one more delivery in the loader.
                    Storage ls = ld.GetComponent<Storage>();
                    foreach (GameObject it in ls.items.ToList()) { ls.Remove(it); Util.KDestroyGameObject(it); }
                    FS(ld).FilterChanged();
                    Pickupable loose = Chunk(SimHashes.Oxygen, L(5, 1), 7f);
                    // Emptier with a canister inside, A2 in reach; the loader of line g is out of A2's reach, so give A2 a reason:
                    // nothing requests O2 near A2 except the emptier itself, which must not be a source.
                    Storage es = em.GetComponent<Storage>();
                    es.Store(Chunk(SimHashes.Oxygen, L(24, 1), 3f).gameObject, true);
                    em.GetComponent<BottleEmptier>().emit = false;
                    float fillerKg = b.storage.MassStored();
                    o.Append("  filler ").Append(b.smi.GetCurrentState().name).Append(' ').Append(K(fillerKg)).Append(" kg, item srcTag=").Append(b.storage.items.Any(i => i.HasTag(GameTags.GasSource))).Append("; loose ").Append(Item(loose)).Append('\n');
                    yield return RunFor(25f);
                    SolidTransferArm arm1 = a1.GetComponent<SolidTransferArm>(), arm2 = a2.GetComponent<SolidTransferArm>();
                    Pickupable inFiller = b.storage.items.Count > 0 ? b.storage.items[0].GetComponent<Pickupable>() : null;
                    o.Append("  after 25 s: filler ").Append(b.smi.GetCurrentState().name).Append(' ').Append(K(b.storage.MassStored())).Append(" kg; loader ").Append(Contents(ld)).Append("; loose left ").Append(string.Join(",", Loose(1, 1, 8, 4, O2).Select(Item))).Append('\n');
                    o.Append("  A1 candidates: ").Append(string.Join(",", arm1.pickupables.Select(Item))).Append(" | A2 candidates: ").Append(string.Join(",", arm2.pickupables.Select(Item))).Append('\n');
                    r.Check(b.storage.MassStored() >= fillerKg - 0.01f, "sweeper left the filler's full canister alone", K(b.storage.MassStored()));
                    r.Check(inFiller == null || !arm1.pickupables.Contains(inFiller), "filler canister is not a sweeper candidate");
                    // The loader passes it on to the rail within seconds: check that it left the floor.
                    r.Check(Loose(1, 1, 8, 4, O2).Count == 0, "sweeper took the loose canister to the loader", Contents(ld) + " rail " + string.Join(",", RailItems(Gas, out _)));
                    r.Check(!es.items.Any(i => arm2.pickupables.Contains(i.GetComponent<Pickupable>())) && es.MassStored() >= 2.99f, "emptier contents are not a sweeper candidate", Contents(em));
                    em.GetComponent<BottleEmptier>().emit = true;
                    dr.SetAutoDrop(true);
                    break;
                }
                case "off":
                {
                    GameObject ld = Obj("LDg"), a1 = Obj("A1g");
                    Storage ls = ld.GetComponent<Storage>();
                    foreach (GameObject it in ls.items.ToList()) { ls.Remove(it); Util.KDestroyGameObject(it); }
                    FS(ld).FilterChanged();
                    Obj("Fg").GetComponent<BottlerAutoDropper>().SetAutoDrop(false);
                    SetOpt("BottleTransport=false", o);
                    r.Check(!Assets.IsTagSolidTransferArmConveyable(O2) && !Assets.IsTagSolidTransferArmConveyable(H2O), "option off: Oxygen/Water no longer sweeper-conveyable");
                    r.Check(Assets.IsTagSolidTransferArmConveyable(SimHashes.SandStone.CreateTag()), "option off: solids still conveyable");
                    Pickupable loose = Chunk(SimHashes.Oxygen, L(6, 1), 6f);
                    yield return RunFor(20f);
                    o.Append("  off, 20 s: loose ").Append(Item(loose)).Append(" stored=").Append(loose != null && loose.storage != null).Append(" loader ").Append(Contents(ld)).Append(" A1 chore=").Append(a1.GetComponent<ChoreDriver>().GetCurrentChore()).Append('\n');
                    r.Check(loose != null && loose.storage == null && ls.MassStored() < 0.01f, "option off: sweeper ignores the canister (vanilla)");
                    SetOpt("BottleTransport=true", o);
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => ls.MassStored() > 5.9f, 30f, ok);
                    o.Append("  on again: loader ").Append(Contents(ld)).Append('\n');
                    r.Check(ok[0], "option on again: sweeper delivers it");
                    Obj("Fg").GetComponent<BottlerAutoDropper>().SetAutoDrop(true);
                    break;
                }
                case "dupe":
                {
                    // A Duplicant and a canister out of the sweepers' reach; the emptier's filter cleared so the loader is the only taker.
                    GameObject ld = Obj("LDg"), em = Obj("EMg");
                    Storage ls = ld.GetComponent<Storage>();
                    Automatable au = ld.GetComponent<Automatable>();
                    Obj("Fg").GetComponent<BottlerAutoDropper>().SetAutoDrop(false);
                    foreach (GameObject it in ls.items.ToList()) { ls.Remove(it); Util.KDestroyGameObject(it); }
                    em.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                    FS(ld).FilterChanged();
                    Pickupable can = Chunk(SimHashes.Oxygen, L(14, 1), 8f);
                    yield return PutDupe(1, L(16, 1), o);
                    o.Append("  loader automationOnly=").Append(au.GetAutomationOnly()).Append(" request=").Append(FS(ld).fetchList != null).Append('\n');
                    yield return RunFor(25f);
                    o.Append("  unticked, 25 s: canister ").Append(Item(can)).Append(" carried=").Append(can != null && can.storage != null && can.storage != ls).Append(" loader ").Append(Contents(ld)).Append(" dupe chore=").Append(Dupe(1).GetComponent<ChoreDriver>().GetCurrentChore()).Append('\n');
                    r.Check(ls.MassStored() < 0.01f, "Allow Manual Use unticked: Duplicant does not supply the loader");
                    au.SetAutomationOnly(false);
                    FS(ld).FilterChanged();
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => ls.MassStored() > 7.9f, 90f, ok);
                    o.Append("  ticked: loader ").Append(Contents(ld)).Append(" after ").Append(ok[0]).Append('\n');
                    r.Check(ok[0], "Allow Manual Use ticked: Duplicant carries the canister to the loader");
                    au.SetAutomationOnly(true);
                    em.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { O2 });
                    FS(ld).FilterChanged();
                    yield return PutDupe(1, L(50, 6), o);
                    Obj("Fg").GetComponent<BottlerAutoDropper>().SetAutoDrop(true);
                    break;
                }
                case "stock":
                    // Containers held in the loaders at save time (paused: nothing moves before the save).
                    Obj("LDg").GetComponent<Storage>().Store(Chunk(SimHashes.Oxygen, L(9, 1), 30f).gameObject, true);
                    Obj("LDl").GetComponent<Storage>().Store(Chunk(SimHashes.Water, L(9, 6), 60f).gameObject, true);
                    o.Append("  stocked: g ").Append(Contents(Obj("LDg"))).Append(", l ").Append(Contents(Obj("LDl"))).Append('\n');
                    break;
                case "stop":
                    // Freeze the lines for a save: fillers keep their containers, emptiers stop.
                    foreach (LineDef d in new[] { Gas, Liq }) Obj(d.P("F")).GetComponent<BottlerAutoDropper>().SetAutoDrop(false);
                    o.Append("  auto-drop off on both fillers\n");
                    break;
                case "state":
                {
                    o.Append("  BottleTransport feature: ").Append(Kit.Feature("BottleTransport")?.Active).Append('\n');
                    foreach (LineDef d in new[] { Gas, Liq })
                    {
                        GameObject ld = Obj(d.P("LD"));
                        o.Append("  ").Append(d.Key).Append(" loader ").Append(Contents(ld)).Append(" filters=").Append(ld == null ? "-" : string.Join(",", ld.GetComponent<TreeFilterable>().GetTags())).Append('\n');
                        o.Append("    rail: ").Append(string.Join(", ", RailItems(d, out _))).Append('\n');
                        o.Append("    end ").Append(d.EndId).Append(": ").Append(Contents(Obj(d.P("END")))).Append("; loose near end: ").Append(string.Join(",", Loose(17, 1 + d.Dy, 30, 4 + d.Dy).Select(Item))).Append('\n');
                        o.Append("    loose near loader/filler: ").Append(string.Join(",", Loose(1, 1 + d.Dy, 16, 4 + d.Dy).Select(Item))).Append('\n');
                        o.Append("    emptier ").Append(Contents(Obj(d.P("EM")))).Append('\n');
                    }
                    break;
                }
            }
        }

        // ================================================================== Job 2: Conveyor Loader deliveries

        private static IEnumerator J2(string[] p, StringBuilder o, Report r)
        {
            var sand = new HashSet<Tag> { SimHashes.SandStone.CreateTag() };
            DiscoveredResources.Instance.Discover(SimHashes.SandStone.CreateTag(), GameTags.BuildableRaw);
            GameObject ld = Obj("L3");
            if (ld == null || p[1] == "setup")
            {
                if (ld == null)
                {
                    ld = Build("SolidConduitInbox", L(34, 1), o); Put("L3", ld);
                    Put("RC3", Build("SolidConduitOutbox", L(38, 1), o));
                    Put("G4", Build("DevGenerator", L(34, 4), o));
                    yield return Kit.Frames(3);
                    yield return DragAt("SolidConduit", Line(34, 1, 38, 1));
                    yield return DragAt("Wire", PathCells(L(34, 4), ld.GetComponent<Building>().GetPowerInputCell()));
                    yield return Kit.Frames(5);
                    ld.GetComponent<TreeFilterable>().UpdateFilters(sand);
                }
                o.Append("  new loader: Automatable.GetAutomationOnly()=").Append(ld.GetComponent<Automatable>().GetAutomationOnly()).Append('\n');
                if (p[1] == "setup") yield break;
            }
            switch (p[1])
            {
                case "auto":
                case "loader":
                {
                    bool manual = p[1] == "loader";
                    float secs = p.Length > 2 ? F(p[2]) : 40f;
                    if (manual)
                    {
                        SetOpt("EfficientSupplyBinTopUp=" + p[3], o);
                        SetOpt("EfficientSupply=" + (p[4] == "on" ? "true" : "false"), o);
                    }
                    Automatable au = ld.GetComponent<Automatable>();
                    if (!manual) r.Check(au.GetAutomationOnly(), "a new Conveyor Loader is automation-only (Allow Manual Use unticked)");
                    au.SetAutomationOnly(!manual);
                    Storage st = ld.GetComponent<Storage>();
                    Storage rc = Obj("RC3").GetComponent<Storage>();
                    foreach (GameObject it in st.items.ToList()) { st.Remove(it); Util.KDestroyGameObject(it); }
                    foreach (GameObject it in rc.items.ToList()) { rc.Remove(it); Util.KDestroyGameObject(it); }
                    foreach (Pickupable pk in Loose(32, 1, 62, 4)) Util.KDestroyGameObject(pk.gameObject);
                    yield return Kit.Frames(2);
                    st.Store(SpawnKg(SimHashes.SandStone, L(34, 1), 300f), true);
                    for (int i = 0; i < 5; i++) SpawnKg(SimHashes.SandStone, L(44 + i * 3, 1), 400f);
                    yield return PutDupe(0, L(60, 1), o);
                    FS(ld).FilterChanged();
                    o.Append("  loader ").Append(Flags(ld)).Append(" automationOnly=").Append(au.GetAutomationOnly()).Append(" request=").Append(FS(ld).fetchList != null).Append('\n');
                    SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
                    float t0 = Now, min = float.MaxValue, drained = 0f, nextDrain = 0f, tMin = 0f, deadline = Time.realtimeSinceStartup + 280f;
                    int trips = 0; float delivered = 0f;
                    Chore last = null;
                    ChoreDriver drv = Dupe(0).GetComponent<ChoreDriver>();
                    var events = new StringBuilder();
                    bool hadReq = FS(ld).fetchList != null;
                    while (Now - t0 < secs && Time.realtimeSinceStartup < deadline)
                    {
                        // Drain 20 kg every 4 game s (5 kg/s) through the receptacle: a rate one Duplicant can keep up with.
                        if (Now - t0 >= nextDrain && rc.items.Count > 0)
                        {
                            // The receptacle merges packets into one stack: take exactly 20 kg.
                            Pickupable taken = rc.items[0].GetComponent<Pickupable>().Take(20f);
                            if (taken != null) { drained += taken.PrimaryElement.Mass; if (taken.storage != null) taken.storage.Remove(taken.gameObject); Util.KDestroyGameObject(taken.gameObject); }
                            nextDrain = Now - t0 + 4f;
                        }
                        float m = st.MassStored();
                        if (m < min) { min = m; tMin = Now - t0; }
                        bool req = FS(ld).fetchList != null;
                        if (req != hadReq) { events.Append(" t=").Append(K(Now - t0)).Append(req ? " ask@" : " closed@").Append(K(m)); hadReq = req; }
                        Chore c = drv.GetCurrentChore();
                        if (c != last && c is FetchAreaChore fac && fac.smi.deliveries.Any(x => x.destination == st))
                        { trips++; float a = fac.smi.deliveries.Where(x => x.destination == st).Sum(x => x.amount); delivered += a; events.Append(" t=").Append(K(Now - t0)).Append(" trip ").Append(K(a)); }
                        last = c;
                        yield return null;
                    }
                    Kit.Pause();
                    o.Append("  events:").Append(events).Append('\n');
                    o.Append("  SUMMARY manual=").Append(manual).Append(manual ? " topup=" + p[3] + " ES=" + p[4] : "").Append(": ").Append(K(Now - t0)).Append(" game s, drained ").Append(K(drained))
                        .Append(" kg, ").Append(trips).Append(" Duplicant trips (").Append(K(delivered)).Append(" kg), min stored ").Append(K(min)).Append(" at t=").Append(K(tMin)).Append(", end ").Append(K(st.MassStored())).Append('\n');
                    if (!manual) r.Check(trips == 0, "unticked: no Duplicant delivery to the loader", trips + " trips");
                    else
                    {
                        r.Check(trips > 0, "ticked: the Duplicant supplies the loader", trips + " trips");
                        r.Check(min > 0f, "ticked: loader never ran dry (topup " + p[3] + ", ES " + p[4] + ")", "min " + K(min));
                    }
                    au.SetAutomationOnly(true);
                    break;
                }
            }
        }
    }
}
