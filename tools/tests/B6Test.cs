// Batch 6 (2026-11-18): BottlerAutoDrop, EfficientSupply, MoreRooms. arg: ';'-separated steps.
// A "lab" is carved into the colony's world (62x11 cells: a corridor y1..3 and five rooms y5..8), see Layout below.
// Lab-relative cells are written x,y. The lab origin and the test Duplicant are kept in %TEMP%\ToolkitProbe\b6lab.txt.
//   find | carve | dupe:<x,y> | run:<s> | save:<name> | opt:<Prop>=<v> | rooms | count | recount
//   bad:setup | bad:fill[:<s>] | bad:menu:<g|l> | bad:click:<g|l>:<text> | bad:watch:<s>:<pump 0|1> | bad:empty
//   bad:partial | bad:disabled:<g|l> | bad:copy | bad:state | bad:optcheck
//   es:run:<El[/El2]>:<cap>:<count>:<spacing>:<kg>:<start>:<detour>:<on|off>[:top] | es:fresh | es:topup | es:loader:<s> | es:stats
//   perf:<s>:<on|off>
//   mr:build | mr:ws | mr:wsvar | mr:gallery | mr:rec | mr:pw | mr:codex | mr:legend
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
    public static class B6Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string StateFile => Path.Combine(Kit.StateDir, "b6lab.txt");
        private const int W = 62, H = 11;
        private static int ox, oy, world;
        private static string dupeName;

        // Layout (lab-relative interiors): corridor 1..60 x 1..3; bay 1..13, workshop 15..28, gallery 30..37,
        // rec room 39..46, private washroom 48..57, all y 5..8.
        private static readonly int[][] Interiors =
        {
            new[] { 1, 1, 60, 3 }, new[] { 1, 5, 13, 8 }, new[] { 15, 5, 28, 8 }, new[] { 30, 5, 37, 8 }, new[] { 39, 5, 46, 8 }, new[] { 48, 5, 57, 8 },
        };
        private static readonly string[] AreaNames = { "corridor", "bay", "workshop", "gallery", "recroom", "privwash" };

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B6 " + arg, o);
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
                    case "find": Find(o, r); break;
                    case "find2": e = Find2(o, r); break;
                    case "origin":
                    {
                        string[] a = p[1].Split(',');
                        File.WriteAllText(StateFile, a[0] + "," + a[1] + "," + world + "," + dupeName);
                        LoadState();
                        o.Append("  origin ").Append(ox).Append(',').Append(oy).Append('\n');
                        break;
                    }
                    case "carve": e = Carve(o, r); break;
                    case "dupe": e = PutDupe(Rel(p[1]), o); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                    case "opt": SetOpt(p[1], o); break;
                    case "rooms": Rooms(o); break;
                    case "pickdupe":
                    {
                        MinionIdentity nd = Kit.Dupes().Where(m => m.GetMyWorldId() == world && Db.Get().Amounts.Calories.Lookup(m) != null && !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).First();
                        File.WriteAllText(StateFile, ox + "," + oy + "," + world + "," + nd.GetProperName());
                        LoadState();
                        o.Append("  dupe now ").Append(dupeName).Append(" at ").Append(XY(Grid.PosToCell(nd))).Append('\n');
                        break;
                    }
                    case "tpabs":
                    {
                        MinionIdentity tm = Kit.Dupes().First(m => m.GetProperName() == p[1]);
                        string[] a = p[2].Split(',');
                        tm.GetComponent<ChoreDriver>().StopChore();
                        tm.GetComponent<Navigator>().Stop();
                        tm.transform.SetPosition(Grid.CellToPos(Grid.XYToCell(int.Parse(a[0]), int.Parse(a[1])), CellAlignment.Bottom, Grid.SceneLayer.Move));
                        tm.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
                        o.Append("  ").Append(p[1]).Append(" moved\n");
                        break;
                    }
                    case "fx": o.Append("  ").Append(dupeName).Append(": ").Append(Fx(Dupe())).Append('\n'); break;
                    case "count": Count(o); break;
                    case "recount":
                        foreach (var c in Game.Instance.roomProber.rooms.Select(x => x.cavity).ToList()) Game.Instance.roomProber.UpdateRoom(c);
                        Count(o);
                        break;
                    case "bad": e = Bad(p, o, r); break;
                    case "es": e = Es(p, o, r); break;
                    case "perf": e = Perf(F(p[1]), p[2] == "on", o); break;
                    case "mr": e = Mr(p, o, r); break;
                    default: o.Append("  unknown step\n"); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        // ------------------------------------------------------------------ lab

        private static void LoadState()
        {
            string[] t = File.ReadAllText(StateFile).Split(',');
            ox = int.Parse(t[0]); oy = int.Parse(t[1]); world = int.Parse(t[2]); dupeName = t[3];
        }

        private static int L(int x, int y) => Grid.XYToCell(ox + x, oy + y);
        private static int Rel(string xy) { string[] a = xy.Split(','); return L(int.Parse(a[0]), int.Parse(a[1])); }
        private static string XY(int cell) { Grid.CellToXY(cell, out int x, out int y); return (x - ox) + "," + (y - oy); }
        private static float F(string s) => float.Parse(s, Inv);
        private static string K(float v) => v.ToString("0.##", Inv);

        private static void Find(StringBuilder o, Report r)
        {
            MinionIdentity d = Kit.Dupes().OrderBy(m => m.GetProperName()).First();
            int w = d.GetMyWorldId();
            WorldContainer wc = ClusterManager.Instance.GetWorld(w);
            int cx = Grid.PosToXY(d.transform.position).x, cy = Grid.PosToXY(d.transform.position).y;
            int minX = (int)wc.minimumBounds.x + 3, minY = (int)wc.minimumBounds.y + 3, maxX = (int)wc.maximumBounds.x - 3 - W, maxY = (int)wc.maximumBounds.y - 3 - H;
            var cands = new List<Vector2I>();
            for (int y = minY; y <= maxY; y += 2)
                for (int x = minX; x <= maxX; x += 2)
                    cands.Add(new Vector2I(x, y));
            cands.Sort((a, b) => (Math.Abs(a.x + W / 2 - cx) + Math.Abs(a.y + H / 2 - cy)).CompareTo(Math.Abs(b.x + W / 2 - cx) + Math.Abs(b.y + H / 2 - cy)));
            foreach (Vector2I c in cands)
            {
                if (Fits(c.x, c.y, w))
                {
                    File.WriteAllText(StateFile, c.x + "," + c.y + "," + w + "," + d.GetProperName());
                    LoadState();
                    o.Append("  lab origin ").Append(c.x).Append(',').Append(c.y).Append(" world ").Append(w).Append(" dupe ").Append(dupeName)
                        .Append(" (dupe at ").Append(cx).Append(',').Append(cy).Append(")\n");
                    r.Check(true, "lab place found");
                    return;
                }
            }
            r.Check(false, "lab place found", cands.Count + " candidates");
        }

        private static IEnumerator Find2(StringBuilder o, Report r)
        {
            // Like find, but away from the current lab, and each candidate is revealed first: worldgen template
            // objects (POIs) only spawn when their cells are revealed.
            int oldX = ox, oldY = oy;
            MinionIdentity d = Dupe();
            WorldContainer wc = ClusterManager.Instance.GetWorld(world);
            int cx = oldX + W / 2, cy = oldY + H / 2;
            int minX = (int)wc.minimumBounds.x + 3, minY = (int)wc.minimumBounds.y + 3, maxX = (int)wc.maximumBounds.x - 3 - W, maxY = (int)wc.maximumBounds.y - 3 - H;
            var cands = new List<Vector2I>();
            for (int y = minY; y <= maxY; y += 3)
                for (int x = minX; x <= maxX; x += 3)
                    if (Math.Abs(x - oldX) > W + 4 || Math.Abs(y - oldY) > H + 4) cands.Add(new Vector2I(x, y));
            cands.Sort((a, b) => (Math.Abs(a.x + W / 2 - cx) + Math.Abs(a.y + H / 2 - cy)).CompareTo(Math.Abs(b.x + W / 2 - cx) + Math.Abs(b.y + H / 2 - cy)));
            int tried = 0;
            foreach (Vector2I c in cands)
            {
                if (!Fits(c.x, c.y, world)) continue;
                tried++;
                for (int y = c.y - 3; y < c.y + H + 3; y++)
                    for (int x = c.x - 3; x < c.x + W + 3; x++)
                        if (Grid.IsValidCell(Grid.XYToCell(x, y))) Grid.Reveal(Grid.XYToCell(x, y));
                yield return Kit.Frames(3);
                if (!Fits(c.x, c.y, world)) continue;
                File.WriteAllText(StateFile, c.x + "," + c.y + "," + world + "," + dupeName);
                LoadState();
                o.Append("  lab2 origin ").Append(c.x).Append(',').Append(c.y).Append(" (old ").Append(oldX).Append(',').Append(oldY).Append(", ").Append(tried).Append(" revealed)\n");
                r.Check(true, "second lab place found");
                yield break;
            }
            r.Check(false, "second lab place found");
        }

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
            o.Append("  deleted ").Append(deleted).Append(" loose objects\n");
            r.Check(Grid.Solid[L(0, 0)] && Grid.Solid[L(14, 6)] && !Grid.Solid[L(5, 1)] && !Grid.Solid[L(20, 6)], "lab carved (walls solid, interiors open)");
            CameraController.Instance.SnapTo(new Vector3(ox + W / 2, oy + H / 2, CameraController.Instance.transform.position.z), 22f);
        }

        private static bool InLab(int cell)
        {
            Grid.CellToXY(cell, out int x, out int y);
            return x >= ox && x < ox + W && y >= oy && y < oy + H;
        }

        private static MinionIdentity Dupe() => Kit.Dupes().First(m => m.GetProperName() == dupeName);

        private static IEnumerator PutDupe(int cell, StringBuilder o)
        {
            MinionIdentity m = Dupe();
            m.GetComponent<ChoreDriver>().StopChore();
            m.GetComponent<Navigator>().Stop();
            Storage carried = m.GetComponent<Storage>();
            foreach (GameObject it in carried.items.ToList())
                if (it != null && (it.GetComponent<ElementChunk>() != null || it.GetComponent<Edible>() != null)) { carried.Remove(it); Util.KDestroyGameObject(it); }
            m.transform.SetPosition(Grid.CellToPos(cell, CellAlignment.Bottom, Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
            Fill(Db.Get().Amounts.Calories.Lookup(m), true);
            Fill(Db.Get().Amounts.Stamina.Lookup(m), true);
            Fill(Db.Get().Amounts.Bladder.Lookup(m), false);
            Fill(Db.Get().Amounts.Stress.Lookup(m), false);
            Schedule s = ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>());
            if (s != null) for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, Db.Get().ScheduleGroups.Worktime);
            ChoreConsumer cc = m.GetComponent<ChoreConsumer>();
            cc.SetPersonalPriority(Db.Get().ChoreGroups.Storage, 5);
            cc.SetPersonalPriority(Db.Get().ChoreGroups.Hauling, 5);
            yield return Kit.Frames(3);
            o.Append("  ").Append(m.GetProperName()).Append(" at ").Append(XY(Grid.PosToCell(m))).Append('\n');
        }

        private static void Fill(AmountInstance a, bool max) { if (a != null) a.SetValue(max ? a.GetMax() : 0f); }

        private static IEnumerator RunFor(float gameSec, int speed = 2)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
            Kit.Unpause();
            yield return Kit.GameSeconds(gameSec, 200f);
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

        private static GameObject Build(string id, int cell, StringBuilder o)
        {
            BuildingDef def = Assets.GetBuildingDef(id);
            GameObject go = def.Build(cell, Orientation.Neutral, null, def.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            if (o != null) o.Append("  built ").Append(id).Append(go == null ? " FAILED" : " at " + XY(cell)).Append('\n');
            return go;
        }

        private static GameObject At(int cell, int layer = 1) => Grid.Objects[cell, layer];

        private static void Kill(GameObject go)
        {
            if (go == null) return;
            Storage st = go.GetComponent<Storage>();
            if (st != null) foreach (GameObject it in st.items.ToList()) { st.Remove(it); Util.KDestroyGameObject(it); }
            Util.KDestroyGameObject(go);
        }

        private static List<Pickupable> Loose(int x0, int y0, int x1, int y1)
        {
            var list = new List<Pickupable>();
            foreach (Pickupable pk in Components.Pickupables.Items)
            {
                if (pk == null || pk.storage != null || pk.GetComponent<MinionIdentity>() != null) continue;
                Grid.CellToXY(Grid.PosToCell(pk), out int x, out int y);
                x -= ox; y -= oy;
                if (x >= x0 && x <= x1 && y >= y0 && y <= y1 && InLab(Grid.PosToCell(pk))) list.Add(pk);
            }
            return list;
        }

        private static string Item(Pickupable pk) => pk.PrefabID().Name + " " + K(pk.PrimaryElement.Mass) + "kg@" + XY(Grid.PosToCell(pk));

        private static string RoomAt(int cell)
        {
            Room room = Game.Instance.roomProber.GetCavityForCell(cell)?.room;
            return room == null ? "(no room)" : room.roomType.Id;
        }

        private static void Rooms(StringBuilder o)
        {
            for (int i = 0; i < Interiors.Length; i++)
            {
                int[] a = Interiors[i];
                CavityInfo cav = Game.Instance.roomProber.GetCavityForCell(L(a[0], a[1]));
                o.Append("  ").Append(AreaNames[i]).Append(": ").Append(cav?.room == null ? "(no room)" : cav.room.roomType.Id + " \"" + cav.room.roomType.Name + "\"")
                    .Append(" cells=").Append(cav == null ? 0 : cav.NumCells)
                    .Append(" buildings=").Append(cav == null ? "" : string.Join(",", cav.buildings.Where(b => b != null).Select(b => b.PrefabID().Name))).Append('\n');
            }
        }

        private static void Count(StringBuilder o)
        {
            var d = new SortedDictionary<string, int>();
            foreach (Room room in Game.Instance.roomProber.rooms)
            {
                string id = room.roomType.Id;
                d[id] = d.TryGetValue(id, out int n) ? n + 1 : 1;
            }
            o.Append("  rooms: ").Append(string.Join(" ", d.Select(kv => kv.Key + "=" + kv.Value))).Append('\n');
        }

        // ------------------------------------------------------------------ BottlerAutoDrop

        private static Bottler Bot(string which) => At(L(which == "g" ? 3 : which == "g2" ? 12 : 9, 5)).GetComponent<Bottler>();

        private static string BState(Bottler b)
        {
            BottlerAutoDropper d = b.GetComponent<BottlerAutoDropper>();
            return b.PrefabID().Name + "@" + XY(Grid.PosToCell(b)) + " state=" + b.smi.GetCurrentState().name + " stored=" + K(b.storage.MassStored()) + "/" + K(b.UserMaxCapacity)
                + " autoDrop=" + (d == null ? "no component" : d.autoDrop.ToString()) + " worker=" + (b.worker != null)
                + " status=[" + string.Join("|", Kit.StatusItems(b.gameObject)) + "]";
        }

        private static List<string> MenuButtons(GameObject go)
        {
            UserMenu um = Game.Instance.userMenu;
            um.buttons.Clear();
            go.Trigger((int)GameHashes.RefreshUserMenu);
            var list = um.buttons.OrderBy(kv => kv.Value).Select(kv => kv.Key.text + " {" + kv.Key.iconName + " " + kv.Value.ToString("0.##", Inv) + "} tip=\"" + (kv.Key.tooltipText ?? "").Replace("\n", " / ") + "\"").ToList();
            um.buttons.Clear();
            return list;
        }

        private static IEnumerator Bad(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "setup":
                {
                    GravitasToolkit.Core.Feature f = Kit.Feature("BottlerAutoDrop");
                    r.Check(f != null && f.Active && !f.Broken, "BottlerAutoDrop active", "wanted=" + f?.Wanted + " broken=" + f?.Broken);
                    GameObject g = Build("GasBottler", L(3, 5), o), l = Build("LiquidBottler", L(9, 5), o), g2 = Build("GasBottler", L(12, 5), o);
                    yield return Kit.Frames(3);
                    g.GetComponent<Bottler>().UserMaxCapacity = 5f;
                    g2.GetComponent<Bottler>().UserMaxCapacity = 5f;
                    l.GetComponent<Bottler>().UserMaxCapacity = 20f;
                    int gin = g.GetComponent<Building>().GetUtilityInputCell(), lin = l.GetComponent<Building>().GetUtilityInputCell();
                    o.Append("  gas input ").Append(XY(gin)).Append(", liquid input ").Append(XY(lin)).Append('\n');
                    CameraController.Instance.SnapTo(new Vector3(ox + 7, oy + 6, CameraController.Instance.transform.position.z), 8f);
                    yield return Kit.Frames(5);
                    yield return Kit.DragUtility("GasConduit", new List<int> { gin, Grid.CellAbove(gin) });
                    yield return Kit.DragUtility("LiquidConduit", new List<int> { lin, Grid.CellAbove(lin) });
                    yield return Kit.Frames(5);
                    r.Check(Grid.Objects[gin, (int)ObjectLayer.GasConduit] != null && Grid.Objects[lin, (int)ObjectLayer.LiquidConduit] != null, "pipes on both inputs");
                    r.Check(g.GetComponent<BottlerAutoDropper>() != null && l.GetComponent<BottlerAutoDropper>() != null, "both fillers have the auto-drop component");
                    o.Append("  ").Append(BState(g.GetComponent<Bottler>())).Append("\n  ").Append(BState(l.GetComponent<Bottler>())).Append('\n');
                    break;
                }
                case "fill":
                {
                    // Pumps until both are full (ready), then a few more seconds: with auto-drop off they must keep it.
                    Bottler g = Bot("g"), l = Bot("l");
                    float more = p.Length > 2 ? F(p[2]) : 6f;
                    bool[] ok = new bool[1];
                    SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
                    float t0 = GameClock.Instance.GetTime();
                    float deadline = Time.realtimeSinceStartup + 90f;
                    float readyAt = -1f;
                    while (Time.realtimeSinceStartup < deadline)
                    {
                        Pump();
                        bool both = g.smi.IsInsideState(g.smi.sm.operational.ready) && l.smi.IsInsideState(l.smi.sm.operational.ready);
                        if (both && readyAt < 0f) readyAt = GameClock.Instance.GetTime();
                        if (readyAt >= 0f && GameClock.Instance.GetTime() - readyAt > more) break;
                        yield return null;
                    }
                    Kit.Pause();
                    o.Append("  ready after ").Append(K(readyAt - t0)).Append(" game s\n  ").Append(BState(g)).Append("\n  ").Append(BState(l)).Append('\n');
                    o.Append("  loose in bay: ").Append(string.Join(", ", Loose(1, 5, 13, 8).Select(Item))).Append('\n');
                    break;
                }
                case "menu":
                {
                    Bottler b = Bot(p[2]);
                    Kit.Focus(b.gameObject, 8f);
                    Kit.Select(b.gameObject);
                    yield return Kit.Frames(6);
                    foreach (string s in MenuButtons(b.gameObject)) o.Append("  button: ").Append(s).Append('\n');
                    o.Append("  ").Append(BState(b)).Append('\n');
                    break;
                }
                case "click":
                {
                    // Invokes the menu button with that text the way the user menu does (wrapped onClick).
                    Bottler b = Bot(p[2]);
                    UserMenu um = Game.Instance.userMenu;
                    um.buttons.Clear();
                    b.gameObject.Trigger((int)GameHashes.RefreshUserMenu);
                    var bi = um.buttons.Select(kv => kv.Key).FirstOrDefault(x => x.text == p[3]);
                    um.buttons.Clear();
                    r.Check(bi != null, "button '" + p[3] + "' present on " + p[2]);
                    bi?.onClick();
                    yield return Kit.Frames(2);
                    o.Append("  ").Append(BState(b)).Append('\n');
                    break;
                }
                case "watch":
                {
                    // Runs (pumping or not) and logs state changes and drops of all three fillers.
                    float secs = F(p[2]);
                    bool pump = p[3] == "1";
                    var bots = new[] { Bot("g"), Bot("l"), Bot("g2") };
                    string[] last = bots.Select(b => b.smi.GetCurrentState().name).ToArray();
                    var seen = new HashSet<Pickupable>(Loose(1, 5, 13, 8));
                    SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
                    float t0 = GameClock.Instance.GetTime();
                    float deadline = Time.realtimeSinceStartup + 150f;
                    while (GameClock.Instance.GetTime() - t0 < secs && Time.realtimeSinceStartup < deadline)
                    {
                        if (pump) Pump();
                        for (int i = 0; i < bots.Length; i++)
                        {
                            string s = bots[i].smi.GetCurrentState().name;
                            if (s != last[i]) { o.Append("  t=").Append(K(GameClock.Instance.GetTime() - t0)).Append(' ').Append(bots[i].PrefabID().Name).Append('@').Append(XY(Grid.PosToCell(bots[i]))).Append(' ').Append(last[i]).Append(" -> ").Append(s).Append(" stored=").Append(K(bots[i].storage.MassStored())).Append('\n'); last[i] = s; }
                        }
                        foreach (Pickupable pk in Loose(1, 5, 13, 8))
                        {
                            if (!seen.Add(pk)) continue;
                            int c = Grid.PosToCell(pk);
                            o.Append("  t=").Append(K(GameClock.Instance.GetTime() - t0)).Append(" DROP ").Append(Item(pk)).Append(" solidCell=").Append(Grid.Solid[c])
                                .Append(" floorBelow=").Append(Grid.Solid[Grid.CellBelow(c)]).Append(" y=").Append(K(pk.transform.position.y - (oy + 5)))
                                .Append(" target=self:").Append(pk.targetWorkable == pk).Append(" srcTag=").Append(pk.KPrefabID.HasTag(GameTags.GasSource) || pk.KPrefabID.HasTag(GameTags.LiquidSource)).Append('\n');
                        }
                        yield return null;
                    }
                    Kit.Pause();
                    foreach (Bottler b in bots)
                    {
                        ChoreProvider cp = b.GetComponent<ChoreProvider>();
                        o.Append("  ").Append(BState(b)).Append(" chores=").Append(cp == null ? 0 : cp.choreWorldMap.Values.Sum(x => x.Count)).Append('\n');
                    }
                    var loose = Loose(1, 5, 13, 8);
                    o.Append("  loose in bay (").Append(loose.Count).Append("): ").Append(string.Join(", ", loose.Select(Item))).Append('\n');
                    o.Append("  reserved/fetch on loose: ").Append(string.Join(", ", loose.Select(x => K(x.ReservedAmount)))).Append('\n');
                    break;
                }
                case "empty":
                {
                    // Clears the fillers, their pipes and the bay floor.
                    foreach (string w in new[] { "g", "l", "g2" })
                    {
                        Bottler b = Bot(w);
                        foreach (GameObject it in b.storage.items.ToList()) { b.storage.Remove(it); Util.KDestroyGameObject(it); }
                    }
                    Game.Instance.gasConduitFlow.EmptyConduit(Bot("g").GetComponent<Building>().GetUtilityInputCell());
                    Game.Instance.gasConduitFlow.EmptyConduit(Grid.CellAbove(Bot("g").GetComponent<Building>().GetUtilityInputCell()));
                    Game.Instance.liquidConduitFlow.EmptyConduit(Bot("l").GetComponent<Building>().GetUtilityInputCell());
                    Game.Instance.liquidConduitFlow.EmptyConduit(Grid.CellAbove(Bot("l").GetComponent<Building>().GetUtilityInputCell()));
                    foreach (Pickupable pk in Loose(1, 5, 13, 8)) Util.KDestroyGameObject(pk.gameObject);
                    yield return RunFor(1f);
                    o.Append("  ").Append(BState(Bot("g"))).Append("\n  ").Append(BState(Bot("l"))).Append('\n');
                    break;
                }
                case "partial":
                {
                    // 2 of 5 kg into the gas filler and 8 of 20 kg into the liquid one, through the pipe; nothing may drop.
                    Bottler g = Bot("g"), l = Bot("l");
                    int gin = g.GetComponent<Building>().GetUtilityInputCell(), lin = l.GetComponent<Building>().GetUtilityInputCell();
                    float gas = 2f, liq = 8f;
                    int before = Loose(1, 5, 13, 8).Count;
                    SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
                    float t0 = GameClock.Instance.GetTime();
                    while (GameClock.Instance.GetTime() - t0 < 10f)
                    {
                        if (gas > 0f) gas -= Game.Instance.gasConduitFlow.AddElement(gin, SimHashes.Oxygen, Mathf.Min(gas, 1f), 293f, byte.MaxValue, 0);
                        if (liq > 0f) liq -= Game.Instance.liquidConduitFlow.AddElement(lin, SimHashes.Water, Mathf.Min(liq, 4f), 293f, byte.MaxValue, 0);
                        yield return null;
                    }
                    Kit.Pause();
                    o.Append("  ").Append(BState(g)).Append("\n  ").Append(BState(l)).Append('\n');
                    r.Check(Loose(1, 5, 13, 8).Count == before && g.storage.MassStored() > 1.5f && l.storage.MassStored() > 7f, "partial containers stay in the fillers", "loose " + before + " -> " + Loose(1, 5, 13, 8).Count);
                    break;
                }
                case "disabled":
                {
                    Bottler b = Bot(p[2]);
                    BuildingEnabledButton be = b.GetComponent<BuildingEnabledButton>();
                    foreach (GameObject it in b.storage.items.ToList()) { b.storage.Remove(it); Util.KDestroyGameObject(it); }
                    be.IsEnabled = false;
                    yield return Kit.Frames(2);
                    if (b.consumer.conduitType == ConduitType.Gas) b.storage.AddGasChunk(SimHashes.Oxygen, b.UserMaxCapacity, 293f, byte.MaxValue, 0, false);
                    else b.storage.AddLiquid(SimHashes.Water, b.UserMaxCapacity, 293f, byte.MaxValue, 0);
                    int before = Loose(1, 5, 13, 8).Count;
                    yield return RunFor(6f);
                    o.Append("  disabled, full: ").Append(BState(b)).Append('\n');
                    r.Check(Loose(1, 5, 13, 8).Count == before && b.storage.MassStored() >= b.UserMaxCapacity - 0.01f, "switched-off filler keeps its full container");
                    be.IsEnabled = true;
                    yield return RunFor(2f);
                    o.Append("  enabled again: ").Append(BState(b)).Append('\n');
                    r.Check(Loose(1, 5, 13, 8).Count > before, "dropped once switched back on");
                    break;
                }
                case "copy":
                {
                    BottlerAutoDropper a = Bot("g").GetComponent<BottlerAutoDropper>(), b = Bot("g2").GetComponent<BottlerAutoDropper>();
                    bool a0 = a.autoDrop, b0 = b.autoDrop;
                    a.SetAutoDrop(true); b.SetAutoDrop(false);
                    b.gameObject.Trigger((int)GameHashes.CopySettings, a.gameObject);
                    r.Check(b.autoDrop, "copy on -> off target becomes on");
                    a.SetAutoDrop(false);
                    b.gameObject.Trigger((int)GameHashes.CopySettings, a.gameObject);
                    r.Check(!b.autoDrop, "copy off -> on target becomes off");
                    a.SetAutoDrop(a0); b.SetAutoDrop(b0);
                    yield return Kit.Frames(2);
                    break;
                }
                case "state":
                    foreach (string w in new[] { "g", "l", "g2" }) o.Append("  ").Append(BState(Bot(w))).Append('\n');
                    o.Append("  loose in bay: ").Append(string.Join(", ", Loose(1, 5, 13, 8).Select(Item))).Append('\n');
                    break;
                case "optcheck":
                {
                    Bottler g = Bot("g");
                    var buttons = MenuButtons(g.gameObject);
                    o.Append("  feature active=").Append(Kit.Feature("BottlerAutoDrop").Active).Append(" buttons: ").Append(string.Join(" | ", buttons.Select(s => s.Split('{')[0].Trim()))).Append('\n');
                    o.Append("  ").Append(BState(g)).Append('\n');
                    break;
                }
            }
        }

        private static void Pump()
        {
            int gin = Bot("g").GetComponent<Building>().GetUtilityInputCell(), lin = Bot("l").GetComponent<Building>().GetUtilityInputCell();
            Game.Instance.gasConduitFlow.AddElement(gin, SimHashes.Oxygen, 1f, 293f, byte.MaxValue, 0);
            Game.Instance.liquidConduitFlow.AddElement(lin, SimHashes.Water, 10f, 293f, byte.MaxValue, 0);
        }

        // ------------------------------------------------------------------ EfficientSupply

        private sealed class Trip
        {
            public float t;
            public string desc;
        }

        private static IEnumerator Es(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "run": yield return EsRun(p, o, r); break;
                case "fresh": yield return EsFresh(o, r); break;
                case "topup": yield return EsTopUp(o, r); break;
                case "loader": yield return EsLoader(F(p[2]), p.Length > 3 && p[3] == "off", o, r); break;
                case "stats": EsStats(o); break;
                case "power":
                {
                    GameObject bat = Locker("Battery", L(51, 1), o);
                    yield return Kit.Frames(3);
                    CameraController.Instance.SnapTo(new Vector3(ox + 49, oy + 2, CameraController.Instance.transform.position.z), 8f);
                    yield return Kit.Frames(5);
                    yield return Kit.DragUtility("Wire", new List<int> { L(48, 1), L(49, 1), L(50, 1), L(51, 1) });
                    var b = bat.GetComponent<Battery>();
                    b.joulesAvailable = b.capacity;
                    yield return RunFor(2f);
                    GameObject inbox = At(L(48, 1));
                    o.Append("  loader operational=").Append(inbox.GetComponent<Operational>().IsOperational).Append(" status=[").Append(string.Join("|", Kit.StatusItems(inbox))).Append("]\n");
                    break;
                }
                case "diag":
                {
                    GameObject bin = At(p.Length > 2 ? Rel(p[2]) : L(2, 1));
                    FilteredStorage fs = FS(bin);
                    MinionIdentity m = Dupe();
                    Navigator nav = m.GetComponent<Navigator>();
                    ChoreConsumer cc = m.GetComponent<ChoreConsumer>();
                    o.Append("  bin request=").Append(fs.fetchList == null ? "none" : string.Join(",", fs.fetchList.FetchOrders.Select(f => K(f.TotalAmount) + " chores=" + f.Chores.Count))).Append(" tags=").Append(string.Join(",", bin.GetComponent<TreeFilterable>().GetTags())).Append('\n');
                    o.Append("  dupe cell ").Append(XY(Grid.PosToCell(m))).Append(" navtype=").Append(nav.CurrentNavType).Append(" reach bin=").Append(nav.CanReach(Grid.PosToCell(bin))).Append(" reach 12,1=").Append(nav.CanReach(L(12, 1))).Append(" reach 6,1=").Append(nav.CanReach(L(6, 1)))
                        .Append(" storagePrio=").Append(cc.GetPersonalPriority(Db.Get().ChoreGroups.Storage)).Append(" haulPrio=").Append(cc.GetPersonalPriority(Db.Get().ChoreGroups.Hauling)).Append('\n');
                    var snap = cc.GetLastPreconditionSnapshot();
                    foreach (var ctx in snap.failedContexts.Where(x => x.chore is FetchChore).Take(10))
                        o.Append("  failed ").Append(ctx.chore.choreType.Id).Append(" -> ").Append(((FetchChore)ctx.chore).destination?.name).Append(" precondition ").Append(ctx.chore.GetPreconditions()[ctx.failedPreconditionId].condition.id).Append('\n');
                    o.Append("  bin operational functional=").Append(bin.GetComponent<Operational>()?.IsFunctional).Append(" operational=").Append(bin.GetComponent<Operational>()?.IsOperational).Append(" stored=").Append(K(bin.GetComponent<Storage>().MassStored())).Append(" current chore=").Append(m.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id).Append('\n');
                    foreach (var ctx in snap.succeededContexts.Take(10))
                        o.Append("  ok ").Append(ctx.chore.choreType.Id).Append('\n');
                    break;
                }
            }
        }

        private static void EsStats(StringBuilder o)
        {
            o.Append("  checks=").Append(EfficientSupply.statChecks).Append(" extended=").Append(EfficientSupply.statExtended).Append(" stacks=").Append(EfficientSupply.statStacks)
                .Append(" kg=").Append(K(EfficientSupply.statKg)).Append(" us/trip=").Append(EfficientSupply.statChecks == 0 ? "-" : (EfficientSupply.statTicks * 1e6 / System.Diagnostics.Stopwatch.Frequency / EfficientSupply.statChecks).ToString("0.0", Inv)).Append('\n');
        }

        private static GameObject Locker(string id, int cell, StringBuilder o)
        {
            GameObject go = At(cell);
            if (go != null && go.PrefabID().Name == id) return go;
            if (go != null) Kill(go);
            return Build(id, cell, o);
        }

        private static void ClearCorridor(int x0)
        {
            foreach (Pickupable pk in Loose(x0, 1, 60, 3)) Util.KDestroyGameObject(pk.gameObject);
        }

        /// <summary>Follows the Duplicant's errands until stop() or time; records each FetchAreaChore it starts.</summary>
        private static IEnumerator Follow(Func<bool> stop, float maxGame, List<Trip> trips, StringBuilder o)
        {
            MinionIdentity m = Dupe();
            ChoreDriver drv = m.GetComponent<ChoreDriver>();
            Chore lastChore = null;
            SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
            float t0 = GameClock.Instance.GetTime();
            float deadline = Time.realtimeSinceStartup + 170f;
            float stopSince = -1f;
            while (GameClock.Instance.GetTime() - t0 < maxGame && Time.realtimeSinceStartup < deadline)
            {
                Chore c = drv.GetCurrentChore();
                if (c != null && c != lastChore)
                {
                    lastChore = c;
                    if (c is FetchAreaChore fac)
                    {
                        var smi = fac.smi;
                        string d = "stacks=" + smi.fetchables.Count + " [" + string.Join(" ", smi.fetchables.Where(x => x != null).Select(x => x.PrefabID().Name.Substring(0, Math.Min(4, x.PrefabID().Name.Length)) + K(x.PrimaryElement.Mass) + "@" + XY(Grid.PosToCell(x)).Split(',')[0])) + "]"
                            + " deliver=" + K(smi.deliveries.Sum(x => x.amount)) + " to " + string.Join(",", smi.deliveries.Select(x => x.destination == null ? "?" : x.destination.PrefabID().Name + "(" + K(x.amount) + ")"))
                            + " rootReq=" + K(smi.rootChore.originalAmount) + " prio=" + smi.rootChore.masterPriority.priority_class;
                        trips.Add(new Trip { t = GameClock.Instance.GetTime() - t0, desc = d });
                        o.Append("  trip ").Append(trips.Count).Append(" t=").Append(K(GameClock.Instance.GetTime() - t0)).Append(' ').Append(d).Append('\n');
                    }
                    else o.Append("  chore t=").Append(K(GameClock.Instance.GetTime() - t0)).Append(' ').Append(c.choreType.Id).Append('\n');
                }
                else if (c == null) lastChore = null;
                if (stop()) { if (stopSince < 0f) stopSince = GameClock.Instance.GetTime(); if (GameClock.Instance.GetTime() - stopSince > 3f) break; }
                else stopSince = -1f;
                yield return null;
            }
            Kit.Pause();
            Chore cur = drv.GetCurrentChore();
            o.Append("  ended after ").Append(K(GameClock.Instance.GetTime() - t0)).Append(" game s; current chore ").Append(cur == null ? "none" : cur.choreType.Id).Append('\n');
        }

        private static string Contents(Storage st) => string.Join(", ", st.items.Where(x => x != null).GroupBy(x => x.PrefabID().Name).Select(g => g.Key + "=" + K(g.Sum(x => x.GetComponent<PrimaryElement>().Mass))));

        private static IEnumerator EsRun(string[] p, StringBuilder o, Report r)
        {
            // es:run:<El[/El2]>:<cap>:<count>:<spacing>:<kg>:<start>:<detour>:<on|off>[:top]
            string[] els = p[2].Split('/');
            float cap = F(p[3]); int count = int.Parse(p[4]); int spacing = int.Parse(p[5]); float kg = F(p[6]); int start = int.Parse(p[7]);
            SetOpt("EfficientSupplyDetour=" + p[8], o);
            SetOpt("EfficientSupply=" + (p[9] == "on" ? "true" : "false"), o);
            bool top = p.Length > 10 && p[10] == "top";
            GameObject bin = Locker("StorageLocker", L(2, 1), o);
            Storage st = bin.GetComponent<Storage>();
            foreach (GameObject it in st.items.ToList()) { st.Remove(it); Util.KDestroyGameObject(it); }
            Tag want = ElementLoader.FindElementByName(els[0]).tag;
            // A young colony has not discovered every element, and filters drop undiscovered tags on spawn.
            foreach (string en in els) { Element de = ElementLoader.FindElementByName(en); DiscoveredResources.Instance.Discover(de.tag, de.materialCategory); }
            yield return Kit.Frames(2);
            bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { want });
            bin.GetComponent<StorageLocker>().UserMaxCapacity = cap;
            bin.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(top ? PriorityScreen.PriorityClass.topPriority : PriorityScreen.PriorityClass.basic, 5));
            FS(bin).FilterChanged();
            yield return PutDupe(L(5, 1), o);
            yield return Kit.Frames(2);
            ClearCorridor(3);
            yield return Kit.Frames(2);
            for (int i = 0; i < count; i++)
            {
                Element el = ElementLoader.FindElementByName(els[i % els.Length]);
                el.substance.SpawnResource(Grid.CellToPosCCC(L(start + i * spacing, 1), Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);
            }
            yield return Kit.Frames(3);
            o.Append("  loose: ").Append(string.Join(", ", Loose(3, 1, 60, 3).Select(Item))).Append('\n');
            var trips = new List<Trip>();
            yield return Follow(() => !Loose(3, 1, 60, 3).Any(x => x.KPrefabID.PrefabTag == want) || st.MassStored() >= cap - 0.6f, 200f, trips, o);
            float got = st.MassStored();
            o.Append("  bin: ").Append(Contents(st)).Append(" (cap ").Append(K(cap)).Append(")\n  left loose: ").Append(string.Join(", ", Loose(3, 1, 60, 3).Select(Item))).Append('\n');
            o.Append("  SUMMARY ").Append(p[2]).Append(" detour=").Append(p[8]).Append(" opt=").Append(p[9]).Append(top ? " !" : "").Append(": trips=").Append(trips.Count).Append(" delivered=").Append(K(got)).Append('\n');
            r.Check(st.items.All(x => x.PrefabID() == want), "bin holds only " + els[0]);
            bin.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 5));
        }

        private static IEnumerator EsFresh(StringBuilder o, Report r)
        {
            SetOpt("EfficientSupplyDetour=40", o);
            SetOpt("EfficientSupply=true", o);
            GameObject bin = At(L(2, 1));
            if (bin != null) bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { SimHashes.Unobtanium.CreateTag() });
            GameObject fridge = Locker("Refrigerator", L(3, 1), o);
            string food = "BasicPlantFood";
            DiscoveredResources.Instance.Discover(new Tag(food), GameTags.Edible);
            yield return Kit.Frames(2);
            fridge.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { new Tag(food) });
            var ff = fridge.GetComponent<FoodFreshnessFilter>();
            r.Check(ff != null, "fridge has the WasteNot freshness filter");
            if (ff != null) ((ISingleSliderControl)ff).SetSliderValue(50f, 0);
            o.Append("  freshness min=").Append(ff == null ? "-" : K(((ISingleSliderControl)ff).GetSliderValue(0))).Append('\n');
            yield return PutDupe(L(5, 1), o);
            yield return Kit.Frames(2);
            ClearCorridor(4);
            yield return Kit.Frames(2);
            float[] fresh = { 90f, 20f, 90f, 20f, 90f };
            for (int i = 0; i < fresh.Length; i++)
            {
                GameObject fo = Util.KInstantiate(Assets.GetPrefab(new Tag(food)), Grid.CellToPosCBC(L(12 + i * 6, 1), Grid.SceneLayer.Ore));
                fo.SetActive(true);
                fo.GetComponent<PrimaryElement>().Units = 3f;
                yield return Kit.Frames(1);
                var rot = fo.GetSMI<Rottable.Instance>();
                if (rot != null) rot.RotValue = rot.def.spoilTime * fresh[i] / 100f;
            }
            yield return Kit.Frames(3);
            o.Append("  loose: ").Append(string.Join(", ", Loose(4, 1, 60, 3).Select(x => Item(x) + " fresh=" + Fresh(x)))).Append('\n');
            yield return PutDupe(L(5, 1), o);
            var trips = new List<Trip>();
            Storage st = fridge.GetComponent<Storage>();
            yield return Follow(() => !Loose(4, 1, 60, 3).Any(x => FreshPct(x) >= 50f), 150f, trips, o);
            o.Append("  fridge: ").Append(string.Join(", ", st.items.Select(x => x.PrefabID().Name + " " + K(x.GetComponent<PrimaryElement>().Units) + "u fresh=" + Fresh(x.GetComponent<Pickupable>())))).Append('\n');
            o.Append("  left loose: ").Append(string.Join(", ", Loose(4, 1, 60, 3).Select(x => Item(x) + " fresh=" + Fresh(x)))).Append('\n');
            r.Check(st.items.All(x => FreshPct(x.GetComponent<Pickupable>()) >= 49f), "fridge got no food under the minimum freshness");
            r.Check(Loose(4, 1, 60, 3).Count(x => FreshPct(x) < 50f) == 2, "both stale stacks left on the floor");
            Kill(fridge);
            if (bin != null) bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
        }

        private static float FreshPct(Pickupable pk) { var rot = pk.GetSMI<Rottable.Instance>(); return rot == null ? 100f : rot.RotConstitutionPercentage * 100f; }
        private static string Fresh(Pickupable pk) => FreshPct(pk).ToString("0", Inv) + "%";

        private static FilteredStorage FS(GameObject go)
        {
            StorageLocker sl = go.GetComponent<StorageLocker>();
            if (sl != null) return sl.filteredStorage;
            return go.GetComponent<SolidConduitInbox>().filteredStorage;
        }

        private static void StoreKg(GameObject go, float kg)
        {
            GameObject chunk = ElementLoader.FindElementByHash(SimHashes.SandStone).substance.SpawnResource(go.transform.position, kg, 293f, byte.MaxValue, 0);
            go.GetComponent<Storage>().Store(chunk, true);
        }

        private static void TakeKg(GameObject go, float kg)
        {
            Storage st = go.GetComponent<Storage>();
            Pickupable pk = st.items.First(x => x != null).GetComponent<Pickupable>();
            Pickupable taken = pk.Take(kg);
            if (taken != null) { if (taken.storage != null) taken.storage.Remove(taken.gameObject); Util.KDestroyGameObject(taken.gameObject); }
        }

        private static string Req(GameObject go)
        {
            FilteredStorage fs = FS(go);
            return go.PrefabID().Name + " stored=" + K(go.GetComponent<Storage>().MassStored()) + " request=" + (fs.fetchList == null ? "none" : K(fs.fetchList.FetchOrders.Sum(x => x.TotalAmount)));
        }

        private static IEnumerator EsTopUp(StringBuilder o, Report r)
        {
            SetOpt("EfficientSupply=true", o);
            SetOpt("EfficientSupplyBinTopUp=100", o);
            GameObject a = Locker("StorageLocker", L(44, 1), o), s = Locker("StorageLockerSmart", L(46, 1), o), inbox = Locker("SolidConduitInbox", L(48, 1), o);
            yield return Kit.Frames(3);
            int outCell = inbox.GetComponent<Building>().GetUtilityOutputCell();
            CameraController.Instance.SnapTo(new Vector3(ox + 48, oy + 2, CameraController.Instance.transform.position.z), 8f);
            yield return Kit.Frames(5);
            yield return Kit.DragUtility("SolidConduit", new List<int> { outCell, Grid.CellRight(outCell), Grid.CellRight(Grid.CellRight(outCell)) });
            yield return Kit.Frames(3);
            o.Append("  loader output ").Append(XY(outCell)).Append(" rail=").Append(Grid.Objects[outCell, (int)ObjectLayer.SolidConduit] != null).Append(" functional=").Append(inbox.GetComponent<Operational>().IsFunctional).Append(" status=[").Append(string.Join("|", Kit.StatusItems(inbox))).Append("]\n");
            DiscoveredResources.Instance.Discover(SimHashes.SandStone.CreateTag(), GameTags.BuildableRaw);
            var sand = new HashSet<Tag> { SimHashes.SandStone.CreateTag() };
            foreach (GameObject go in new[] { a, s, inbox })
            {
                go.GetComponent<TreeFilterable>().UpdateFilters(sand);
                Storage st = go.GetComponent<Storage>();
                foreach (GameObject it in st.items.ToList()) { st.Remove(it); Util.KDestroyGameObject(it); }
            }
            a.GetComponent<StorageLocker>().UserMaxCapacity = 1000f;
            s.GetComponent<StorageLocker>().UserMaxCapacity = 1000f;
            float inboxCap = inbox.GetComponent<Storage>().capacityKg;
            o.Append("  loader capacity ").Append(K(inboxCap)).Append('\n');
            StoreKg(a, 990f); StoreKg(s, 990f); StoreKg(inbox, inboxCap - 10f);
            // As when a delivery completes (FilteredStorage.OnFetchComplete re-evaluates the request).
            FS(a).FilterChanged(); FS(s).FilterChanged(); FS(inbox).FilterChanged();
            yield return Kit.Frames(3);
            o.Append("  10 kg short, topup 100: ").Append(Req(a)).Append(" | ").Append(Req(s)).Append(" | ").Append(Req(inbox)).Append('\n');
            r.Check(FS(a).fetchList == null, "Storage Bin 10 kg short asks nothing (topup 100)");
            r.Check(FS(s).fetchList != null, "Smart Storage Bin 10 kg short still asks");
            r.Check(FS(inbox).fetchList == null, "Conveyor Loader 10 kg short asks nothing (topup 100)");
            TakeKg(a, 85f);
            yield return Kit.Frames(2);
            o.Append("  95 kg short: ").Append(Req(a)).Append('\n');
            r.Check(FS(a).fetchList == null, "95 kg short still waits");
            TakeKg(a, 10f);
            yield return Kit.Frames(2);
            o.Append("  105 kg short: ").Append(Req(a)).Append('\n');
            r.Check(FS(a).fetchList != null, "105 kg short asks");
            StoreKg(a, 95f);
            FS(a).FilterChanged();
            yield return Kit.Frames(2);
            o.Append("  back to 10 kg short: ").Append(Req(a)).Append('\n');
            SetOpt("EfficientSupplyBinTopUp=0", o);
            yield return Kit.Frames(2);
            o.Append("  topup 0: ").Append(Req(a)).Append(" | ").Append(Req(inbox)).Append('\n');
            r.Check(FS(a).fetchList != null && FS(inbox).fetchList != null, "topup 0 asks at once");
            SetOpt("EfficientSupplyBinTopUp=100", o);
            FS(a).FilterChanged(); FS(inbox).FilterChanged();
            yield return Kit.Frames(2);
            o.Append("  topup 100 again: ").Append(Req(a)).Append('\n');
            SetOpt("EfficientSupply=false", o);
            yield return Kit.Frames(2);
            o.Append("  feature off: ").Append(Req(a)).Append(" | ").Append(Req(inbox)).Append('\n');
            r.Check(FS(a).fetchList != null && FS(inbox).fetchList != null, "feature toggled off asks at once");
            SetOpt("EfficientSupply=true", o);
            Kill(a); Kill(s);
            yield return Kit.Frames(2);
        }

        private static IEnumerator EsLoader(float secs, bool vanilla, StringBuilder o, Report r)
        {
            // The loader is drained 20 kg per game second, like a conveyor rail; the Duplicant refills it from stacks in the corridor.
            SetOpt("EfficientSupply=" + (vanilla ? "false" : "true"), o);
            SetOpt("EfficientSupplyBinTopUp=100", o);
            GameObject bin = At(L(2, 1));
            if (bin != null) bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
            GameObject inbox = Locker("SolidConduitInbox", L(48, 1), o);
            Storage st = inbox.GetComponent<Storage>();
            FS(inbox).FilterChanged();
            ClearCorridor(3);
            yield return Kit.Frames(2);
            for (int i = 0; i < 4; i++)
                ElementLoader.FindElementByHash(SimHashes.SandStone).substance.SpawnResource(Grid.CellToPosCCC(L(20 + i * 6, 1), Grid.SceneLayer.Ore), 400f, 293f, byte.MaxValue, 0, prevent_merge: true);
            yield return PutDupe(L(40, 1), o);
            SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
            float t0 = GameClock.Instance.GetTime(), next = t0 + 1f, min = float.MaxValue;
            float deadline = Time.realtimeSinceStartup + 170f;
            bool hadReq = FS(inbox).fetchList != null;
            Chore last = null;
            ChoreDriver drv = Dupe().GetComponent<ChoreDriver>();
            while (GameClock.Instance.GetTime() - t0 < secs && Time.realtimeSinceStartup < deadline)
            {
                if (GameClock.Instance.GetTime() >= next)
                {
                    next += 1f;
                    if (st.MassStored() > 0f) TakeKg(inbox, Mathf.Min(20f, st.MassStored()));
                }
                min = Mathf.Min(min, st.MassStored());
                bool req = FS(inbox).fetchList != null;
                if (req != hadReq) { o.Append("  t=").Append(K(GameClock.Instance.GetTime() - t0)).Append(" request ").Append(req ? "made" : "closed").Append(" stored=").Append(K(st.MassStored())).Append('\n'); hadReq = req; }
                Chore c = drv.GetCurrentChore();
                if (c != last && c is FetchAreaChore fac) o.Append("  t=").Append(K(GameClock.Instance.GetTime() - t0)).Append(" trip deliver=").Append(K(fac.smi.deliveries.Sum(x => x.amount))).Append('\n');
                last = c;
                yield return null;
            }
            Kit.Pause();
            o.Append("  min stored ").Append(K(min)).Append(", end ").Append(K(st.MassStored())).Append('\n');
            r.Check(min > 0f, "Conveyor Loader never ran dry", "min " + K(min));
        }

        // ------------------------------------------------------------------ performance

        private static IEnumerator Perf(float secs, bool on, StringBuilder o)
        {
            SetOpt("EfficientSupply=" + (on ? "true" : "false"), o);
            EfficientSupply.statChecks = EfficientSupply.statExtended = EfficientSupply.statStacks = 0;
            EfficientSupply.statKg = 0f; EfficientSupply.statTicks = 0L;
            SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
            yield return Kit.RealSeconds(3f);
            float t0 = Time.realtimeSinceStartup, g0 = GameClock.Instance.GetTime();
            int frames = 0; var dts = new List<float>();
            long checks = 0, ext = 0, stacks = 0, ticks = 0; int lastChecks = 0, lastExt = 0, lastStacks = 0; long lastTicks = 0;
            while (Time.realtimeSinceStartup - t0 < secs)
            {
                frames++; dts.Add(Time.unscaledDeltaTime);
                if (EfficientSupply.statChecks < lastChecks) { checks += lastChecks; ext += lastExt; stacks += lastStacks; ticks += lastTicks; }
                lastChecks = EfficientSupply.statChecks; lastExt = EfficientSupply.statExtended; lastStacks = EfficientSupply.statStacks; lastTicks = EfficientSupply.statTicks;
                yield return null;
            }
            checks += lastChecks; ext += lastExt; stacks += lastStacks; ticks += lastTicks;
            Kit.Pause();
            dts.Sort();
            o.Append("  ES ").Append(on ? "on" : "off").Append(": ").Append(frames).Append(" frames in ").Append(K(secs)).Append(" s real, ").Append(K(GameClock.Instance.GetTime() - g0)).Append(" game s; mean frame ")
                .Append((dts.Average() * 1000f).ToString("0.0", Inv)).Append(" ms, p95 ").Append((dts[(int)(dts.Count * 0.95f)] * 1000f).ToString("0.0", Inv)).Append(" ms\n");
            o.Append("  trips started=").Append(checks).Append(" topped up=").Append(ext).Append(" extra stacks=").Append(stacks).Append(" us/trip=")
                .Append(checks == 0 ? "-" : (ticks * 1e6 / System.Diagnostics.Stopwatch.Frequency / checks).ToString("0.0", Inv)).Append('\n');
        }

        // ------------------------------------------------------------------ MoreRooms

        private static void Finish(GameObject art, bool finished)
        {
            Artable a = art.GetComponent<Artable>();
            if (!finished) { a.SetDefault(); return; }
            var stages = Db.GetArtableStages().GetPrefabStages(art.PrefabID()).Where(s => s.id != "Default").ToList();
            a.SetStage(stages.Last().id, true);
        }

        private static string Fx(MinionIdentity m)
        {
            Effects fx = m.GetComponent<Effects>();
            var ids = new[] { "GravitasToolkit_RoomGallery", "RoomPark", "RoomNatureReserve", "GravitasToolkit_RoomPrivateWashroom", "RoomBathroom", "RoomLatrine" };
            string s = string.Join(" ", ids.Where(fx.HasEffect).Select(id => id + "(" + K(fx.Get(id).timeRemaining) + "s)"));
            AttributeInstance qol = Db.Get().Attributes.QualityOfLife.Lookup(m);
            string mods = string.Join(", ", Enumerable.Range(0, qol.Modifiers.Count).Select(i => qol.Modifiers[i]).Where(x => x.Description != null && (x.Description.Contains("Gallery") || x.Description.Contains("Park") || x.Description.Contains("Nature") || x.Description.Contains("Washroom") || x.Description.Contains("Latrine")))
                .Select(x => x.Description + " " + K(x.Value)));
            return "effects[" + s + "] morale modifiers[" + mods + "]";
        }

        private static IEnumerator Settle()
        {
            yield return RunFor(1.3f);
        }

        private static IEnumerator EnterRoom(int inside, int target)
        {
            MinionIdentity m = Dupe();
            m.GetComponent<ChoreDriver>().StopChore();
            m.GetComponent<Navigator>().Stop();
            // Out of the room first so the room monitor sees a change.
            m.transform.SetPosition(Grid.CellToPos(L(5, 1), CellAlignment.Bottom, Grid.SceneLayer.Move));
            m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(L(6, 1));
            SpeedControlScreen.Instance.SetSpeed(1); Kit.Unpause();
            bool[] ok = new bool[1];
            yield return Kit.Until(() => Grid.PosToCell(m) == L(6, 1), 15f, ok);
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPos(inside, CellAlignment.Bottom, Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
            m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(target);
            yield return Kit.Until(() => Grid.PosToCell(m) == target, 20f, ok);
            yield return Kit.Frames(5);
            Kit.Pause();
        }

        private static IEnumerator Mr(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "build":
                {
                    GravitasToolkit.Core.Feature f = Kit.Feature("MoreRooms");
                    r.Check(f != null && f.Active, "MoreRooms active");
                    r.Check(MoreRooms.Workshop != null && MoreRooms.Gallery != null && MoreRooms.PrivateWashroom != null, "three room types registered");
                    Build("CraftingTable", L(16, 5), o); Build("CraftingTable", L(20, 5), o);
                    Finish(Build("SmallSculpture", L(31, 5), o), true); Finish(Build("SmallSculpture", L(35, 5), o), true);
                    Build("ArcadeMachine", L(41, 5), o);
                    Finish(Build("SmallSculpture", L(44, 5), o), true); Finish(Build("SmallSculpture", L(46, 5), o), true);
                    Build("FlushToilet", L(48, 5), o); Build("WashSink", L(51, 5), o); Finish(Build("SmallSculpture", L(54, 5), o), true);
                    BuildingDef wall = Assets.GetBuildingDef("ExteriorWall");
                    for (int y = 5; y <= 8; y++)
                        for (int x = 48; x <= 57; x++)
                            wall.Build(L(x, y), Orientation.Neutral, null, wall.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
                    Build("CraftingTable", L(55, 1), o);
                    yield return Settle();
                    Rooms(o);
                    r.Equal("GravitasToolkit_Workshop", RoomAt(L(15, 5)), "workshop room type");
                    r.Equal("GravitasToolkit_Gallery", RoomAt(L(30, 5)), "gallery room type");
                    r.Equal("RecRoom", RoomAt(L(39, 5)), "rec room with two sculptures stays a Rec Room");
                    r.Equal("GravitasToolkit_PrivateWashroom", RoomAt(L(48, 5)), "private washroom room type");
                    break;
                }
                case "ws":
                {
                    GameObject a = At(L(16, 5)), outside = At(L(55, 1));
                    MinionIdentity m = Dupe();
                    WorkerBase w = m.GetComponent<WorkerBase>();
                    yield return PutDupe(L(18, 5), o);
                    var wa = a.GetComponent<ComplexFabricatorWorkable>();
                    float inRoom = wa.GetEfficiencyMultiplier(w);
                    o.Append("  station in Workshop: status=[").Append(string.Join("|", Kit.StatusItems(a))).Append("] boosts=").Append(string.Join(",", wa.efficiencyBoosts.Select(b => b.providerName + "+" + K(b.value)))).Append(" multiplier=").Append(inRoom.ToString("0.000", Inv)).Append('\n');
                    r.Check(Kit.StatusItems(a).Any(s => s.Contains("Workshop")), "Workshop status on the station");
                    SetOpt("MoreRoomsWorkshop=false", o);
                    yield return Kit.Frames(2);
                    float off = wa.GetEfficiencyMultiplier(w);
                    o.Append("  same station, Workshop off: room=").Append(RoomAt(L(15, 5))).Append(" status=[").Append(string.Join("|", Kit.StatusItems(a))).Append("] multiplier=").Append(off.ToString("0.000", Inv)).Append(" ratio=").Append((inRoom / off).ToString("0.000", Inv)).Append('\n');
                    r.Check(Mathf.Abs(inRoom - off - 0.10f) < 0.001f, "Workshop adds +0.10 work efficiency");
                    SetOpt("MoreRoomsWorkshop=true", o);
                    yield return Kit.Frames(2);
                    o.Append("  Workshop on again: room=").Append(RoomAt(L(15, 5))).Append(" multiplier=").Append(wa.GetEfficiencyMultiplier(w).ToString("0.000", Inv)).Append('\n');
                    yield return PutDupe(L(57, 1), o);
                    float outM = outside.GetComponent<ComplexFabricatorWorkable>().GetEfficiencyMultiplier(w);
                    o.Append("  corridor station: multiplier=").Append(outM.ToString("0.000", Inv)).Append(" status=[").Append(string.Join("|", Kit.StatusItems(outside))).Append("]\n");
                    yield return PutDupe(L(5, 1), o);
                    break;
                }
                case "wsvar":
                {
                    Kill(At(L(20, 5)));
                    GameObject grill = Build("CookingStation", L(24, 5), o);
                    yield return Settle();
                    o.Append("  one station + Electric Grill: ").Append(RoomAt(L(15, 5))).Append('\n');
                    r.Check(RoomAt(L(15, 5)) != "GravitasToolkit_Workshop", "Electric Grill does not count as a station");
                    Kill(grill);
                    Build("CraftingTable", L(20, 5), o);
                    GameObject gen = Build("Generator", L(26, 5), o), bat = Build("Battery", L(23, 5), o);
                    yield return Settle();
                    o.Append("  two stations + coal generator + battery: ").Append(RoomAt(L(15, 5))).Append('\n');
                    r.Equal("PowerPlant", RoomAt(L(15, 5)), "Power Plant equipment makes it a Power Plant");
                    Kill(gen); Kill(bat);
                    yield return Settle();
                    r.Equal("GravitasToolkit_Workshop", RoomAt(L(15, 5)), "Workshop again after removing the generator");
                    break;
                }
                case "gallery":
                {
                    MinionIdentity m = Dupe();
                    Effects fx = m.GetComponent<Effects>();
                    foreach (string id in new[] { "GravitasToolkit_RoomGallery", "RoomPark", "RoomNatureReserve" }) fx.Remove(id);
                    yield return EnterRoom(L(36, 5), L(32, 5));
                    o.Append("  walked into the Gallery: ").Append(Fx(m)).Append('\n');
                    r.Check(fx.HasEffect("GravitasToolkit_RoomGallery") && Mathf.Abs(fx.Get("GravitasToolkit_RoomGallery").timeRemaining - 240f) < 5f, "Gallery effect (0.4 cycles) on entering");
                    fx.Remove("GravitasToolkit_RoomGallery"); fx.Add("RoomPark", true);
                    yield return EnterRoom(L(36, 5), L(32, 5));
                    o.Append("  had Park, entered Gallery: ").Append(Fx(m)).Append('\n');
                    r.Check(fx.HasEffect("GravitasToolkit_RoomGallery") && !fx.HasEffect("RoomPark"), "Gallery replaces Park (no stacking)");
                    fx.Remove("GravitasToolkit_RoomGallery"); fx.Add("RoomNatureReserve", true);
                    yield return EnterRoom(L(36, 5), L(32, 5));
                    o.Append("  had Nature Reserve, entered Gallery: ").Append(Fx(m)).Append('\n');
                    r.Check(fx.HasEffect("RoomNatureReserve") && !fx.HasEffect("GravitasToolkit_RoomGallery"), "Nature Reserve is never replaced");
                    fx.Remove("RoomNatureReserve");
                    GameObject s1 = At(L(31, 5));
                    Finish(s1, false);
                    yield return Settle();
                    o.Append("  one sculpture unfinished: ").Append(RoomAt(L(30, 5))).Append('\n');
                    r.Check(RoomAt(L(30, 5)) != "GravitasToolkit_Gallery", "unfinished artwork does not count");
                    Finish(s1, true);
                    GameObject sign = Build("ParkSign", L(33, 5), o);
                    yield return Settle();
                    o.Append("  with a Park Sign: ").Append(RoomAt(L(30, 5))).Append('\n');
                    r.Check(RoomAt(L(30, 5)) != "GravitasToolkit_Gallery", "a Park Sign takes precedence over the Gallery");
                    Kill(sign);
                    yield return Settle();
                    r.Equal("GravitasToolkit_Gallery", RoomAt(L(30, 5)), "Gallery again");
                    yield return EnterRoom(L(36, 5), L(32, 5));
                    o.Append("  re-entered: ").Append(Fx(m)).Append('\n');
                    break;
                }
                case "pw":
                {
                    MinionIdentity m = Dupe();
                    Effects fx = m.GetComponent<Effects>();
                    fx.Remove("GravitasToolkit_RoomPrivateWashroom"); fx.Add("RoomBathroom", true);
                    GameObject toilet = At(L(48, 5));
                    Room room = Game.Instance.roomProber.GetRoomOfGameObject(toilet);
                    o.Append("  before use: ").Append(Fx(m)).Append('\n');
                    // What ToiletWorkableUse.OnStartWork does for the Duplicant using the toilet.
                    room.roomType.TriggerRoomEffects(toilet.GetComponent<KPrefabID>(), fx);
                    o.Append("  after use in ").Append(room.roomType.Id).Append(": ").Append(Fx(m)).Append('\n');
                    r.Check(fx.HasEffect("GravitasToolkit_RoomPrivateWashroom") && !fx.HasEffect("RoomBathroom") && Mathf.Abs(fx.Get("GravitasToolkit_RoomPrivateWashroom").timeRemaining - 660f) < 5f, "Private Washroom effect replaces the Washroom's");
                    GameObject t2 = Build("FlushToilet", L(56, 5), o);
                    yield return Settle();
                    o.Append("  second toilet: ").Append(RoomAt(L(48, 5))).Append('\n');
                    r.Equal("PlumbedBathroom", RoomAt(L(48, 5)), "second toilet reverts to Washroom");
                    Kill(t2);
                    yield return Settle();
                    GameObject wallPiece = At(L(57, 8), (int)ObjectLayer.Backwall);
                    Kill(wallPiece);
                    yield return Settle();
                    o.Append("  one backwall cell missing: ").Append(RoomAt(L(48, 5))).Append('\n');
                    r.Equal("PlumbedBathroom", RoomAt(L(48, 5)), "missing backwall reverts to Washroom");
                    BuildingDef wall = Assets.GetBuildingDef("ExteriorWall");
                    wall.Build(L(57, 8), Orientation.Neutral, null, wall.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
                    yield return Settle();
                    r.Equal("GravitasToolkit_PrivateWashroom", RoomAt(L(48, 5)), "private washroom again");
                    break;
                }
                case "codex":
                {
                    foreach (var kv in CodexCache.entries.Where(e => e.Key.Contains("ROOMS")))
                    {
                        CodexEntry ce = kv.Value;
                        foreach (SubEntry se in ce.subEntries.Where(s => s.id.StartsWith("GravitasToolkit_")))
                        {
                            var texts = new List<string>();
                            foreach (ContentContainer cc in se.contentContainers ?? new List<ContentContainer>())
                                foreach (ICodexWidget wdg in cc?.content ?? new List<ICodexWidget>())
                                    if (wdg is CodexText ct && ct.text != null) texts.Add(ct.text.Replace("\n", " / "));
                            string all = string.Join(" || ", texts);
                            o.Append("  ").Append(kv.Key).Append('/').Append(se.id).Append(": ").Append(all).Append('\n');
                            r.Check(!all.Contains("MISSING"), "codex " + se.id + " has no missing strings");
                        }
                    }
                    break;
                }
                case "legend":
                {
                    var types = Db.Get().RoomTypes.resources.Where(t => t.category != Db.Get().RoomTypeCategories.None).OrderBy(t => t.sortKey);
                    o.Append("  by sortKey: ").Append(string.Join(", ", types.Select(t => t.sortKey + ":" + t.Name + "[" + t.category.Id + "]"))).Append('\n');
                    break;
                }
            }
        }
    }
}
