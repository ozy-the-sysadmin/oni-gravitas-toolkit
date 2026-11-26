// Leftovers batch (2026-11-18). arg: ';'-separated steps; cells as x,y.
// TubeCrossings, Duplicant-built ladder replacement in a crossing:
//   crossings                         tube cells holding a ladder; per cell the Duplicants that can reach it
//   tubefree[:<n>]                    tube cells without a ladder where a Fire Pole could be placed (n listed)
//   xspawn:<x,y>:<Def>                instant-built building there (BuildingDef.Build), e.g. a Fire Pole into a tube cell
//   xreplace:<x,y>:<Def>[:<Element>]  what BuildTool does without instant build: TryPlace, then the replacement site
//                                     (TryReplaceTile + ReplacementLayer); priority 9
//   xdrop:<Element>:<kg>:<x,y>        drops material at the cell of the nearest Duplicant that can reach x,y
//   xwait:<x,y>:<Def>:<game s>        runs at speed 3 until the building layer there is a finished <Def>; logs the site state
//   xcell:<x,y>                       layers, Grid flags, tube connections and network, tube/ladder nav validity
// Added asteroid, rockets (Spaced Out):
//   wcheck                            every WorldContainer and starmap entity: ids, bounds in the grid, overlaps,
//                                     WorldIdx, starmap registration/visibility, added/removed vs the cluster's own layout,
//                                     dangling asteroid entities and worldgen spawnables
//   rocket:<world id>                 launch pads on the start world and on that world (instant build), CO2 engine +
//                                     small habitat; destination = that world's pad; launch; ClusterTraveler steps to it;
//                                     waits for the landing
//   wdupe:<world id>                  moves a Duplicant next to the pad there (as a warp portal does) and walks it
//   wsite:<world id>:<Def>            a construction site near that Duplicant, priority 9, material dropped at its feet
//   save:<name>                       saves as ToolkitTest\<name>.sav
// ClusterSetup dialog (destination screen):
//   dlg:open | dlg:page:<Page>[:<slot>] | dlg:texts | dlg:radius | dlg:click:<button name> | dlg:close:<ok|cancel>
//   dlg:scroll                        scroll pane geometry (screen px, top-left), what a raycast at an empty point hits
//   dlg:wheel:<n>[:<x>:<y>]           n wheel notches down through the EventSystem at the empty point (or x,y)
//   dlg:catcher:<on|off>              the scroll pane's transparent background catches the pointer or not
// Separate entry points: Load (arg = save name in ToolkitTest), Menu (pause, then quit to the main menu).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ToolkitTests
{
    public static class LeftoversTest
    {
        private static string SaveDir => Kit.SaveDir;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static MinionIdentity migrated;
        private static LaunchPad destinationPad;

        public static string Load(string arg)
        {
            string path = SaveDir + arg + ".sav";
            if (!System.IO.File.Exists(path))
            {
                return "ERR no " + path + "\nRESULT FAIL";
            }
            LoadScreen.DoLoad(path);
            return "loading " + path + "\nRESULT PASS 1/1";
        }

        public static IEnumerator Menu(string arg, StringBuilder o)
        {
            // Paused first, as the game's pause menu is: leaving a running colony stalled for seconds under Moono.
            if (SpeedControlScreen.Instance != null)
            {
                Kit.Pause();
                yield return Kit.Frames(3);
            }
            PauseScreen.TriggerQuitGame();
            o.Append("quitting to the main menu\nRESULT PASS 1/1");
        }

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Leftovers", o);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                switch (p[0])
                {
                    case "crossings": Crossings(o); break;
                    case "tubefree": TubeFree(o, p.Length > 1 ? int.Parse(p[1]) : 8); break;
                    case "xspawn":
                    {
                        GameObject go = Kit.SpawnBuilding(p[2], Cell(p[1]), out string fail);
                        r.Check(go != null, "instant " + p[2] + " at " + p[1], fail);
                        yield return Kit.Frames(5);
                        Describe(o, Cell(p[1]));
                        break;
                    }
                    case "xreplace": XReplace(o, r, p); yield return Kit.Frames(5); Describe(o, Cell(p[1])); break;
                    case "xdrop": XDrop(o, r, p); break;
                    case "xwait": yield return XWait(o, r, p); break;
                    case "xcell": Describe(o, Cell(p[1])); break;
                    case "tp":
                    {
                        // tp:<name>:<x,y> puts a Duplicant on that cell (same world)
                        MinionIdentity m = Kit.Dupes().First(d => d.GetProperName() == p[1]);
                        m.GetComponent<Navigator>().Stop();
                        m.transform.SetPosition(Grid.CellToPos(Cell(p[2]), CellAlignment.Bottom, Grid.SceneLayer.Move));
                        yield return Kit.Frames(5);
                        o.Append("  ").Append(p[1]).Append(" at ").Append(XY(Grid.PosToCell(m))).Append('\n');
                        break;
                    }
                    case "wcheck": WorldCheck(o, r); break;
                    case "rocket": yield return Rocket(o, r, int.Parse(p[1])); break;
                    case "wdupe": yield return WalkDupe(o, r, int.Parse(p[1])); break;
                    case "wsite": WSite(o, r, int.Parse(p[1]), p[2]); break;
                    case "save":
                    {
                        string res = SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, true);
                        o.Append("  saved ").Append(res).Append('\n');
                        break;
                    }
                    case "dlg": yield return Dialog(o, r, p); break;
                    default: o.Append("  unknown step\n"); break;
                }
                yield return null;
            }
            r.Summary();
        }

        // ------------------------------------------------------------------------------------
        // Tube crossings
        // ------------------------------------------------------------------------------------

        private static void Crossings(StringBuilder o)
        {
            foreach (GameObject tube in Kit.Find("TravelTube"))
            {
                int c = Grid.PosToCell(tube);
                GameObject top = Grid.Objects[c, (int)ObjectLayer.Building];
                if (top == null || top == tube || top.GetComponent<Ladder>() == null) continue;
                o.Append("  ").Append(XY(c)).Append(" w").Append(Grid.WorldIdx[c]).Append(' ').Append(top.PrefabID().Name).Append(" reach:");
                foreach (MinionIdentity m in Kit.Dupes())
                {
                    Navigator nav = m.GetComponent<Navigator>();
                    if (m.GetMyWorldId() == Grid.WorldIdx[c] && nav.CanReach(c)) o.Append(' ').Append(m.GetProperName()).Append('(').Append(nav.GetNavigationCost(c)).Append(')');
                }
                o.Append('\n');
            }
        }

        private static void TubeFree(StringBuilder o, int n)
        {
            BuildingDef pole = Assets.GetBuildingDef("FirePole");
            int count = 0;
            foreach (GameObject tube in Kit.Find("TravelTube"))
            {
                int c = Grid.PosToCell(tube);
                if (Grid.Objects[c, (int)ObjectLayer.Building] != tube) continue;
                if (!pole.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) || !pole.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _)) continue;
                int reach = Kit.Dupes().Count(m => m.GetMyWorldId() == Grid.WorldIdx[c] && m.GetComponent<Navigator>().CanReach(c));
                o.Append("  ").Append(XY(c)).Append(" conn=").Append(Game.Instance.travelTubeSystem.GetConnections(c, false)).Append(" reachableBy=").Append(reach).Append('\n');
                if (++count >= n) break;
            }
        }

        private static void XReplace(StringBuilder o, Report r, string[] p)
        {
            int cell = Cell(p[1]);
            BuildingDef def = Assets.GetBuildingDef(p[2]);
            Tag[] mats = p.Length > 3 ? new[] { ((SimHashes)Enum.Parse(typeof(SimHashes), p[3])).CreateTag() } : def.DefaultElements().ToArray();
            Vector3 pos = Grid.CellToPosCBC(cell, Grid.SceneLayer.Building);
            GameObject placed = def.TryPlace(null, pos, Orientation.Neutral, mats, (string)null);
            o.Append("  TryPlace: ").Append(placed == null ? "refused (expected: the ladder holds the cell)" : "PLACED " + Kit.Describe(placed)).Append('\n');
            if (placed != null)
            {
                r.Check(false, "TryPlace refused in a crossing", Kit.Describe(placed));
                return;
            }
            GameObject cand = def.GetReplacementCandidate(cell);
            bool occupied = def.IsReplacementLayerOccupied(cell);
            BuildingComplete bc = cand != null ? cand.GetComponent<BuildingComplete>() : null;
            bool canReplace = bc != null && bc.Def.Replaceable && def.CanReplace(cand);
            o.Append("  candidate=").Append(cand == null ? "none" : cand.PrefabID().Name).Append(" replaceLayerOccupied=").Append(occupied).Append(" canReplace=").Append(canReplace).Append('\n');
            if (!r.Check(canReplace && !occupied, "replacement allowed", "")) return;
            GameObject site = def.TryReplaceTile(null, pos, Orientation.Neutral, mats, 0);
            if (site != null) Grid.Objects[cell, (int)def.ReplacementLayer] = site;
            if (!r.Check(site != null, "replacement site placed", "TryReplaceTile returned null")) return;
            site.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
            Constructable con = site.GetComponent<Constructable>();
            o.Append("  site ").Append(Kit.Describe(site)).Append(" replacement=").Append(con.IsReplacementTile).Append(" materials=").Append(string.Join(",", con.SelectedElementsTags.Select(t => t.Name).ToArray())).Append('\n');
        }

        private static void XDrop(StringBuilder o, Report r, string[] p)
        {
            SimHashes el = (SimHashes)Enum.Parse(typeof(SimHashes), p[1]);
            float kg = float.Parse(p[2], Inv);
            int site = Cell(p[3]);
            MinionIdentity best = null;
            int bestCost = int.MaxValue;
            foreach (MinionIdentity m in Kit.Dupes())
            {
                Navigator nav = m.GetComponent<Navigator>();
                if (m.GetMyWorldId() != Grid.WorldIdx[site] || !nav.CanReach(site)) continue;
                int cost = nav.GetNavigationCost(site);
                if (cost < bestCost) { bestCost = cost; best = m; }
            }
            if (!r.Check(best != null, "a Duplicant can reach " + p[3], "")) return;
            int at = Grid.PosToCell(best);
            ElementLoader.FindElementByHash(el).substance.SpawnResource(Grid.CellToPosCCC(at, Grid.SceneLayer.Ore), kg, 293.15f, byte.MaxValue, 0);
            o.Append("  ").Append(kg).Append(" kg ").Append(el).Append(" dropped at ").Append(XY(at)).Append(" (").Append(best.GetProperName()).Append(", cost to site ").Append(bestCost).Append(")\n");
        }

        private static IEnumerator XWait(StringBuilder o, Report r, string[] p)
        {
            int cell = Cell(p[1]);
            string def = p[2];
            float limit = float.Parse(p[3], Inv);
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            float t0 = GameClock.Instance.GetTime();
            float real0 = Time.realtimeSinceStartup;
            float nextLog = 0f;
            bool done = false;
            while (GameClock.Instance.GetTime() - t0 < limit && Time.realtimeSinceStartup - real0 < 280f)
            {
                GameObject top = Grid.Objects[cell, (int)ObjectLayer.Building];
                if (top != null && top.GetComponent<BuildingComplete>() != null && top.PrefabID().Name == def) { done = true; break; }
                float t = GameClock.Instance.GetTime() - t0;
                if (t >= nextLog)
                {
                    nextLog = t + 15f;
                    GameObject site = Grid.Objects[cell, (int)ObjectLayer.ReplacementLadder] ?? Grid.Objects[cell, (int)ObjectLayer.ReplacementTile];
                    o.Append("  t=").Append(t.ToString("F0", Inv)).Append(" site=").Append(site == null ? "none" : site.PrefabID().Name);
                    if (site != null)
                    {
                        Constructable con = site.GetComponent<Constructable>();
                        o.Append(" stored=").Append(con.storage.MassStored().ToString("F1", Inv)).Append(" status=[").Append(string.Join("; ", Kit.StatusItems(site).ToArray())).Append(']');
                    }
                    o.Append('\n');
                }
                yield return null;
            }
            Kit.Pause();
            o.Append("  after ").Append((GameClock.Instance.GetTime() - t0).ToString("F0", Inv)).Append(" game s (").Append((Time.realtimeSinceStartup - real0).ToString("F0", Inv)).Append(" real s)\n");
            r.Check(done, "Duplicant finished " + def + " at " + p[1], "");
            Describe(o, cell);
            GameObject tube = Grid.Objects[cell, (int)ObjectLayer.TravelTubeTile];
            r.Check(tube != null && Grid.HasTube[cell], "tube still in the crossing", "");
            r.Check(Game.Instance.travelTubeSystem.GetNetworkForCell(cell) != null, "tube cell still in a tube network", "");
        }

        private static void Describe(StringBuilder o, int cell)
        {
            o.Append("  ").Append(XY(cell)).Append(':');
            foreach (ObjectLayer l in new[] { ObjectLayer.Building, ObjectLayer.LadderTile, ObjectLayer.TravelTubeTile, ObjectLayer.ReplacementLadder, ObjectLayer.ReplacementTile, ObjectLayer.ReplacementTravelTube })
            {
                GameObject go = Grid.Objects[cell, (int)l];
                if (go != null) o.Append(' ').Append(l).Append('=').Append(go.PrefabID().Name).Append('#').Append(go.GetInstanceID());
            }
            var sys = Game.Instance.travelTubeSystem;
            var net = sys.GetNetworkForCell(cell);
            NavTable table = Kit.Dupes().FirstOrDefault()?.GetComponent<Navigator>().NavGrid.NavTable;
            o.Append(" | ladder=").Append(Grid.HasLadder[cell]).Append(" pole=").Append(Grid.HasPole[cell]).Append(" tube=").Append(Grid.HasTube[cell])
                .Append(" conn=").Append(sys.GetConnections(cell, false)).Append(" net=").Append(net == null ? "none" : net.id.ToString())
                .Append(" nav tube/ladder/pole=").Append(table == null ? "?" : table.IsValid(cell, NavType.Tube) + "/" + table.IsValid(cell, NavType.Ladder) + "/" + table.IsValid(cell, NavType.Pole)).Append('\n');
        }

        // ------------------------------------------------------------------------------------
        // Worlds and rockets
        // ------------------------------------------------------------------------------------

        private static void WorldCheck(StringBuilder o, Report r)
        {
            int gw = Grid.WidthInCells, gh = Grid.HeightInCells;
            o.Append("  grid ").Append(gw).Append('x').Append(gh).Append('\n');
            var worlds = ClusterManager.Instance.WorldContainers.ToList();
            ProcGen.ClusterLayout layout = CustomGameSettings.Instance.GetCurrentClusterLayout();
            HashSet<string> own = new HashSet<string>(layout != null ? layout.worldPlacements.Select(pl => pl.world) : Enumerable.Empty<string>());
            o.Append("  cluster ").Append(layout?.filePath).Append(" own worlds: ").Append(string.Join(", ", own.ToArray())).Append('\n');
            r.Check(worlds.Select(w => w.id).Distinct().Count() == worlds.Count, "world ids unique", "");
            foreach (WorldContainer w in worlds)
            {
                Vector2I off = w.WorldOffset, size = w.WorldSize;
                bool inGrid = off.x >= 0 && off.y >= 0 && off.x + size.x <= gw && off.y + size.y <= gh && size.x > 0 && size.y > 0;
                string tag = w.IsModuleInterior ? "interior" : own.Contains(w.worldName) ? "own" : "ADDED";
                o.Append("  world ").Append(w.id).Append(' ').Append(w.worldName).Append(" [").Append(tag).Append("] offset=").Append(off).Append(" size=").Append(size)
                    .Append(" discovered=").Append(w.IsDiscovered).Append(" parent=").Append(w.ParentWorldId);
                r.Check(inGrid, "world " + w.id + " inside the grid", off + " " + size);
                r.Check(ClusterManager.Instance.GetWorld(w.id) == w, "GetWorld(" + w.id + ")", "");
                int centre = Grid.XYToCell(off.x + size.x / 2, off.y + size.y / 2);
                int corner = Grid.XYToCell(off.x, off.y);
                int far = Grid.XYToCell(off.x + size.x - 1, off.y + size.y - 1);
                r.Check(Grid.WorldIdx[centre] == w.id && Grid.WorldIdx[corner] == w.id && Grid.WorldIdx[far] == w.id, "WorldIdx of world " + w.id,
                    Grid.WorldIdx[centre] + "/" + Grid.WorldIdx[corner] + "/" + Grid.WorldIdx[far]);
                foreach (WorldContainer v in worlds)
                {
                    if (v.id <= w.id) continue;
                    bool overlap = off.x < v.WorldOffset.x + v.WorldSize.x && v.WorldOffset.x < off.x + size.x && off.y < v.WorldOffset.y + v.WorldSize.y && v.WorldOffset.y < off.y + size.y;
                    r.Check(!overlap, "worlds " + w.id + " and " + v.id + " do not overlap", "");
                }
                if (!w.IsModuleInterior)
                {
                    ClusterGridEntity e = w.GetComponent<ClusterGridEntity>();
                    bool registered = e != null && ClusterGrid.Instance.cellContents.TryGetValue(e.Location, out var list) && list.Contains(e);
                    o.Append(" starmap=").Append(e == null ? "none" : e.Location.R + "," + e.Location.Q).Append(" ring=").Append(e == null ? -1 : ClusterGrid.Instance.GetCellRing(e.Location))
                        .Append(" visible=").Append(e != null && ClusterGrid.Instance.IsVisible(e));
                    r.Check(registered, "world " + w.id + " registered on the starmap", "");
                    r.Check(e == null || ClusterGrid.Instance.IsValidCell(e.Location), "world " + w.id + " starmap cell valid", "");
                }
                o.Append('\n');
            }
            int dangling = 0, asteroids = 0;
            foreach (var kv in ClusterGrid.Instance.cellContents)
            {
                foreach (ClusterGridEntity e in kv.Value)
                {
                    if (e is AsteroidGridEntity)
                    {
                        asteroids++;
                        WorldContainer wc = e.GetComponent<WorldContainer>();
                        if (wc == null || !worlds.Contains(wc)) { dangling++; o.Append("  DANGLING asteroid entity at ").Append(kv.Key).Append(' ').Append(e.Name).Append('\n'); }
                    }
                }
            }
            r.Check(dangling == 0, "no asteroid entity without a world", dangling.ToString());
            r.Check(asteroids == worlds.Count(w => !w.IsModuleInterior), "one asteroid entity per asteroid world", asteroids + " vs " + worlds.Count(w => !w.IsModuleInterior));
            int badSpawn = SaveGame.Instance.worldGenSpawner.spawnables.Count(s => !Grid.IsValidCell(s.cell) || ClusterManager.Instance.GetWorld(Grid.WorldIdx[s.cell]) == null);
            r.Check(badSpawn == 0, "worldgen spawnables all on live worlds", badSpawn.ToString());
            foreach (Clustercraft c in Components.Clustercrafts.Items)
            {
                o.Append("  craft '").Append(c.Name).Append("' status=").Append(c.Status).Append(" at ").Append(c.Location.R).Append(',').Append(c.Location.Q)
                    .Append(" interior world=").Append(c.ModuleInterface.GetInteriorWorld()?.id.ToString() ?? "none").Append('\n');
            }
        }

        private static LaunchPad BuildPad(int worldId, StringBuilder o)
        {
            for (int i = 0; i < 40; i++)
            {
                int c = ClusterManager.Instance.GetRandomSurfaceCell(worldId, 9);
                if (c < 0) continue;
                Vector2I xy = Grid.CellToXY(c);
                int cell = Grid.XYToCell(xy.x - 4, xy.y);
                GameObject pad = Kit.SpawnBuilding("LaunchPad", cell, out string fail);
                if (pad != null)
                {
                    o.Append("  launch pad on world ").Append(worldId).Append(" at ").Append(XY(cell)).Append('\n');
                    return pad.GetComponent<LaunchPad>();
                }
            }
            o.Append("  no launch pad site on world ").Append(worldId).Append('\n');
            return null;
        }

        private static IEnumerator Rocket(StringBuilder o, Report r, int dest)
        {
            WorldContainer start = ClusterManager.Instance.GetStartWorld();
            WorldContainer target = ClusterManager.Instance.GetWorld(dest);
            if (!r.Require(target != null && !target.IsModuleInterior && target != start, "destination world " + dest, "")) yield break;
            bool ib = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;
            try
            {
                LaunchPad padA = BuildPad(start.id, o);
                destinationPad = BuildPad(dest, o);
                if (!r.Require(padA != null && destinationPad != null, "launch pads built", "")) yield break;
                yield return Kit.Frames(5);
                BuildingDef engineDef = Assets.GetBuildingDef("CO2Engine");
                BuildingDef habitatDef = Assets.GetBuildingDef("HabitatModuleSmall");
                GameObject engine = padA.AddBaseModule(engineDef, engineDef.DefaultElements().ToArray());
                yield return Kit.Frames(5);
                GameObject habitat = engine.GetComponent<ReorderableBuilding>().AddModule(habitatDef, habitatDef.DefaultElements().ToArray());
                yield return Kit.Frames(30);
                Clustercraft craft = engine.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>();
                if (!r.Require(craft != null && habitat != null, "rocket assembled", "")) yield break;
                o.Append("  craft '").Append(craft.Name).Append("' status=").Append(craft.Status).Append(" height=").Append(craft.ModuleInterface.RocketHeight)
                    .Append(" interior=").Append(craft.ModuleInterface.GetInteriorWorld()?.id.ToString() ?? "none").Append('\n');
                AxialI loc = target.GetComponent<ClusterGridEntity>().Location;
                var fog = SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>();
                fog.RevealLocation(loc, 0);
                r.Check(ClusterGrid.Instance.IsVisible(target.GetComponent<ClusterGridEntity>()), "added world visible on the starmap once revealed", "");
                RocketClusterDestinationSelector sel = craft.ModuleInterface.GetClusterDestinationSelector();
                sel.SetDestination(loc);
                sel.SetDestinationPad(destinationPad);
                ClusterTraveler traveler = craft.GetComponent<ClusterTraveler>();
                if (traveler.CurrentPath == null || traveler.CurrentPath.Count == 0)
                {
                    o.Append("  no path through the fog; revealing the map\n");
                    fog.DEBUG_REVEAL_ENTIRE_MAP();
                    sel.SetDestination(loc);
                    sel.SetDestinationPad(destinationPad);
                }
                o.Append("  destination world ").Append(sel.GetDestinationWorld()).Append(" pad ").Append(sel.GetDestinationPad() == destinationPad)
                    .Append(" landing=").Append(craft.CanLandAtPad(destinationPad, out string why)).Append(' ').Append(why).Append(" path ").Append(traveler.CurrentPath?.Count ?? -1).Append(" hexes\n");
                r.Check(sel.GetDestinationWorld() == dest, "destination is the added world", sel.GetDestinationWorld().ToString());
                SpeedControlScreen.Instance.SetSpeed(2);
                Kit.Unpause();
                craft.Launch(false);
                bool[] ok = new bool[1];
                yield return Kit.Until(() => craft.Status == Clustercraft.CraftStatus.InFlight, 150f, ok);
                if (!r.Require(ok[0], "rocket in flight", craft.Status.ToString())) yield break;
                int steps = 0;
                while (craft.Location != loc && steps < 60)
                {
                    if (!traveler.AdvancePathOneStep()) { o.Append("  step refused at ").Append(craft.Location.R).Append(',').Append(craft.Location.Q).Append('\n'); break; }
                    steps++;
                    yield return Kit.Frames(2);
                }
                o.Append("  travelled ").Append(steps).Append(" hexes, now at ").Append(craft.Location.R).Append(',').Append(craft.Location.Q).Append(" status ").Append(craft.Status).Append('\n');
                r.Check(craft.Location == loc, "rocket reached the added world's hex", "");
                yield return Kit.Until(() => craft.Status == Clustercraft.CraftStatus.Grounded && destinationPad.HasRocket(), 150f, ok);
                r.Check(ok[0], "rocket landed on the added world's pad", craft.Status.ToString());
                o.Append("  status ").Append(craft.Status).Append(" pad rocket=").Append(destinationPad.HasRocket()).Append(" module worlds:");
                foreach (var m in craft.ModuleInterface.ClusterModules) o.Append(' ').Append(m.Get().GetMyWorldId());
                o.Append(" world discovered=").Append(target.IsDiscovered).Append('\n');
                r.Check(craft.ModuleInterface.ClusterModules.All(m => m.Get().GetMyWorldId() == dest), "modules stand on the added world", "");
            }
            finally
            {
                DebugHandler.InstantBuildMode = ib;
                Kit.Pause();
            }
        }

        private static IEnumerator WalkDupe(StringBuilder o, Report r, int dest)
        {
            if (!r.Require(destinationPad != null, "a pad on the destination (run rocket first)", "")) yield break;
            MinionIdentity m = Kit.Dupes().FirstOrDefault(d => d.GetMyWorldId() != dest);
            if (!r.Require(m != null, "a Duplicant elsewhere", "")) yield break;
            int padCell = Grid.PosToCell(destinationPad);
            int cell = Grid.OffsetCell(padCell, 4, 0);
            if (!Grid.IsValidCell(cell) || Grid.Solid[cell]) cell = Grid.OffsetCell(padCell, -4, 0);
            int prev = m.GetMyWorldId();
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPos(cell, CellAlignment.Bottom, Grid.SceneLayer.Move));
            ClusterManager.Instance.MigrateMinion(m, dest, prev);
            migrated = m;
            SpeedControlScreen.Instance.SetSpeed(0);
            Kit.Unpause();
            yield return Kit.GameSeconds(3f, 20f);
            Navigator nav = m.GetComponent<Navigator>();
            o.Append("  ").Append(m.GetProperName()).Append(" now at ").Append(XY(Grid.PosToCell(m))).Append(" world ").Append(m.GetMyWorldId()).Append(" nav ").Append(nav.CurrentNavType).Append('\n');
            r.Check(m.GetMyWorldId() == dest, "Duplicant on the added world", m.GetMyWorldId().ToString());
            int here = Grid.PosToCell(m);
            int target = -1, best = 0;
            Vector2I c = Grid.CellToXY(here);
            for (int dy = -6; dy <= 6; dy++)
                for (int dx = -12; dx <= 12; dx++)
                {
                    int t = Grid.XYToCell(c.x + dx, c.y + dy);
                    if (!Grid.IsValidCell(t) || Grid.WorldIdx[t] != dest || !nav.CanReach(t)) continue;
                    int cost = nav.GetNavigationCost(t);
                    if (cost > best) { best = cost; target = t; }
                }
            if (!r.Require(target >= 0, "a reachable cell around the Duplicant", "")) { Kit.Pause(); yield break; }
            m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(target);
            SpeedControlScreen.Instance.SetSpeed(2);
            bool[] ok = new bool[1];
            yield return Kit.Until(() => Grid.PosToCell(m) == target && !nav.IsMoving(), 90f, ok);
            Kit.Pause();
            o.Append("  walked to ").Append(XY(target)).Append(" (cost ").Append(best).Append("), now at ").Append(XY(Grid.PosToCell(m))).Append('\n');
            r.Check(ok[0], "Duplicant walked on the added world", "");
        }

        private static void WSite(StringBuilder o, Report r, int dest, string defId)
        {
            if (migrated == null) migrated = Kit.Dupes().FirstOrDefault(d => d.GetMyWorldId() == dest);
            if (!r.Require(migrated != null, "a Duplicant on the added world (run wdupe first)", "")) return;
            BuildingDef def = Assets.GetBuildingDef(defId);
            int near = Grid.PosToCell(migrated);
            int cell = Grid.InvalidCell;
            // The Duplicant's own column first (fresh asteroids are mostly fogged; FindPlaceableCell skips fog).
            foreach (int c in new[] { near, Grid.CellLeft(near), Grid.CellRight(near) })
            {
                if (def.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) && def.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _)) { cell = c; break; }
            }
            if (cell == Grid.InvalidCell) cell = Kit.FindPlaceableCell(defId, Grid.CellAbove(near), 6);
            if (!r.Require(cell != Grid.InvalidCell && migrated.GetComponent<Navigator>().CanReach(cell), "a reachable site cell", "")) return;
            Tag[] mats = def.DefaultElements().ToArray();
            // TryPlace only places on the active world, as the build tool does.
            ClusterManager.Instance.SetActiveWorld(dest);
            GameObject site = def.TryPlace(null, Grid.CellToPosCBC(cell, def.SceneLayer), Orientation.Neutral, mats, (string)null);
            if (!r.Require(site != null, "site placed", "")) return;
            site.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
            Element el = ElementLoader.GetElement(mats[0]);
            if (el != null) el.substance.SpawnResource(Grid.CellToPosCCC(near, Grid.SceneLayer.Ore), def.Mass[0] + 50f, 293.15f, byte.MaxValue, 0);
            o.Append("  site ").Append(defId).Append(" at ").Append(XY(cell)).Append(" world ").Append(site.GetMyWorldId()).Append(", ").Append(el?.id.ToString() ?? mats[0].Name).Append(" dropped at ").Append(XY(near)).Append('\n');
            r.Check(site.GetMyWorldId() == dest, "site on the added world", "");
        }

        // ------------------------------------------------------------------------------------
        // ClusterSetup dialog
        // ------------------------------------------------------------------------------------

        private static GameObject DialogRoot => ClusterSetupDialog.openDialog != null ? ClusterSetupDialog.openDialog.gameObject : null;

        private static IEnumerator Dialog(StringBuilder o, Report r, string[] p)
        {
            switch (p[1])
            {
                case "open":
                    ClusterSetup.OpenDialog();
                    yield return Kit.Frames(10);
                    r.Check(DialogRoot != null, "dialog open", "");
                    Texts(o);
                    break;
                case "page":
                    ClusterSetupDialog.GoTo((ClusterSetupDialog.Page)Enum.Parse(typeof(ClusterSetupDialog.Page), p[2]), p.Length > 3 ? int.Parse(p[3]) : 0);
                    yield return Kit.Frames(10);
                    Texts(o);
                    break;
                case "texts": Texts(o); break;
                case "radius":
                {
                    var orig = ClusterSetupDialog.original;
                    var draft = ClusterSetupDialog.draft;
                    List<int> radii = ClusterSetupModel.FittingRadii(orig, draft, ClusterSetupDialog.seed);
                    int chosen = ClusterSetupModel.ChosenRadius(orig, draft);
                    o.Append("  seed ").Append(ClusterSetupDialog.seed).Append(" own ").Append(orig.numRings).Append(" chosen ").Append(chosen).Append(" fitting [").Append(string.Join(",", radii.Select(x => x.ToString()).ToArray())).Append("]\n");
                    r.Check(radii.Count == 0 || radii.Contains(chosen), "chosen radius is one that fits", chosen.ToString());
                    foreach (string n in new[] { "Smaller", "Larger" })
                    {
                        KButton b = Find(n)?.GetComponent<KButton>();
                        o.Append("  ").Append(n).Append(b == null ? " absent" : " interactable=" + b.isInteractable).Append('\n');
                    }
                    break;
                }
                case "click":
                {
                    KButton b = Find(p[2])?.GetComponent<KButton>();
                    if (!r.Require(b != null, "button " + p[2], "")) break;
                    b.SignalClick(KKeyCode.Mouse0);
                    yield return Kit.Frames(10);
                    Texts(o);
                    break;
                }
                case "close":
                {
                    KButton b = Find(p[2] == "ok" ? "ok" : PeterHan.PLib.UI.PDialog.DIALOG_KEY_CLOSE)?.GetComponent<KButton>();
                    if (!r.Require(b != null, "dialog button " + p[2], "")) break;
                    b.SignalClick(KKeyCode.Mouse0);
                    yield return Kit.Frames(10);
                    o.Append("  open now: ").Append(DialogRoot != null).Append('\n');
                    break;
                }
                case "scroll": ScrollInfo(o); break;
                case "top":
                {
                    KScrollRect sr = DialogRoot?.GetComponentInChildren<KScrollRect>();
                    if (sr != null) { sr.StopMovement(); sr.verticalNormalizedPosition = 1f; }
                    yield return Kit.Frames(5);
                    ScrollInfo(o);
                    break;
                }
                case "catcher":
                {
                    KScrollRect sr = DialogRoot?.GetComponentInChildren<KScrollRect>();
                    Image img = sr != null ? sr.GetComponent<Image>() : null;
                    if (img != null) img.raycastTarget = p[2] == "on";
                    o.Append("  catcher image ").Append(img == null ? "absent" : "raycastTarget=" + img.raycastTarget).Append('\n');
                    break;
                }
                case "wheel":
                {
                    KScrollRect sr = DialogRoot?.GetComponentInChildren<KScrollRect>();
                    if (!r.Require(sr != null, "scroll pane", "")) break;
                    Vector2 pt = p.Length > 4 ? new Vector2(float.Parse(p[3], Inv), float.Parse(p[4], Inv)) : EmptyPoint(sr);
                    int n = int.Parse(p[2]);
                    float y0 = sr.content.anchoredPosition.y;
                    int handled = 0;
                    for (int i = 0; i < n; i++)
                    {
                        PointerEventData ped = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = new Vector2(pt.x, Screen.height - pt.y), scrollDelta = new Vector2(0f, -1f) };
                        List<RaycastResult> hits = new List<RaycastResult>();
                        UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, hits);
                        if (hits.Count > 0)
                        {
                            ped.pointerCurrentRaycast = hits[0];
                            GameObject h = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, ped, ExecuteEvents.scrollHandler);
                            if (h != null && h == sr.gameObject) handled++;
                        }
                        yield return Kit.Frames(6);
                    }
                    yield return Kit.RealSeconds(0.5f);
                    float max = Mathf.Max(0f, sr.content.rect.height - sr.viewport.rect.height);
                    o.Append("  ").Append(n).Append(" notches at ").Append(pt).Append(": handled by the scroll pane ").Append(handled).Append(", content y ").Append(y0.ToString("F0", Inv)).Append(" -> ")
                        .Append(sr.content.anchoredPosition.y.ToString("F0", Inv)).Append(" of max ").Append(max.ToString("F0", Inv)).Append(" normalized ").Append(sr.verticalNormalizedPosition.ToString("F2", Inv)).Append('\n');
                    break;
                }
            }
        }

        private static GameObject Find(string name)
        {
            GameObject root = DialogRoot;
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name && t.gameObject.activeInHierarchy) return t.gameObject;
            return null;
        }

        private static void Texts(StringBuilder o)
        {
            GameObject root = DialogRoot;
            o.Append("  page ").Append(ClusterSetupDialog.page).Append(": ").Append(root == null ? "(no dialog)" : string.Join(" | ", Kit.Texts(root).Select(t => t.Replace("\n", " ")).ToArray())).Append('\n');
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            Canvas canvas = rt.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return Rect.MinMaxRect(a.x, Screen.height - b.y, b.x, Screen.height - a.y);
        }

        /// <summary>A point inside the viewport, near its right edge, mid-height: right of most rows.</summary>
        private static Vector2 EmptyPoint(KScrollRect sr)
        {
            Rect v = ScreenRect(sr.viewport);
            return new Vector2(v.xMax - 30f, v.center.y);
        }

        private static void ScrollInfo(StringBuilder o)
        {
            KScrollRect sr = DialogRoot?.GetComponentInChildren<KScrollRect>();
            if (sr == null) { o.Append("  no scroll pane\n"); return; }
            Rect v = ScreenRect(sr.viewport);
            float max = Mathf.Max(0f, sr.content.rect.height - sr.viewport.rect.height);
            o.Append("  viewport screen ").Append(v).Append(" content h ").Append(sr.content.rect.height.ToString("F0", Inv)).Append(" viewport h ").Append(sr.viewport.rect.height.ToString("F0", Inv))
                .Append(" y ").Append(sr.content.anchoredPosition.y.ToString("F0", Inv)).Append(" max ").Append(max.ToString("F0", Inv)).Append('\n');
            float bottom = float.MinValue;
            foreach (RectTransform child in sr.content)
            {
                Rect c = ScreenRect(child);
                bottom = Mathf.Max(bottom, c.yMax);
            }
            Rect content = ScreenRect(sr.content);
            o.Append("  content screen bottom ").Append(content.yMax.ToString("F0", Inv)).Append(", lowest child bottom ").Append(bottom.ToString("F0", Inv)).Append('\n');
            Vector2 pt = EmptyPoint(sr);
            PointerEventData ped = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = new Vector2(pt.x, Screen.height - pt.y) };
            List<RaycastResult> hits = new List<RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, hits);
            GameObject first = hits.Count > 0 ? hits[0].gameObject : null;
            GameObject handler = first != null ? ExecuteEvents.GetEventHandler<IScrollHandler>(first) : null;
            o.Append("  empty point ").Append(pt).Append(" hits ").Append(first == null ? "nothing" : first.name).Append(" -> scroll handler ").Append(handler == null ? "none" : handler.name)
                .Append(handler == sr.gameObject ? " (the pane)" : "").Append('\n');
        }

        private static string XY(int cell) { Vector2I v = Grid.CellToXY(cell); return v.x + "," + v.y; }

        private static int Cell(string xy) { string[] a = xy.Split(','); return Grid.XYToCell(int.Parse(a[0]), int.Parse(a[1])); }
    }
}
