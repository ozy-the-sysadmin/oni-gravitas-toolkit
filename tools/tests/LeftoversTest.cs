// Leftovers batch. arg: ';'-separated steps; cells as x,y.
// TubeCrossings, Duplicant-built ladder replacement in a crossing:
//   xspawn:<x,y>:<Def>                instant-built building there (BuildingDef.Build), e.g. a Fire Pole into a tube cell
//   xreplace:<x,y>:<Def>[:<Element>]  what BuildTool does without instant build: TryPlace, then the replacement site
//                                     (TryReplaceTile + ReplacementLayer); priority 9
//   xdrop:<Element>:<kg>:<x,y>        drops material at the cell of the nearest Duplicant that can reach x,y
//   xwait:<x,y>:<Def>:<game s>        runs at speed 3 until the building layer there is a finished <Def>; logs the site state
// Added asteroid, rockets (Spaced Out):
//   rocket:<world id>                 launch pads on the start world and on that world (instant build), CO2 engine +
//                                     small habitat; destination = that world's pad; launch; ClusterTraveler steps to it;
//                                     waits for the landing
//   wdupe:<world id>                  moves a Duplicant next to the pad there (as a warp portal does) and walks it
//   wsite:<world id>:<Def>            a construction site near that Duplicant, priority 9, material dropped at its feet
//   save:<name>                       saves as ToolkitTest\<name>.sav
// Separate entry points: Load (arg = save name in ToolkitTest), Menu (pause, then quit to the main menu).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class LeftoversTest
    {
        private static string SaveDir => Kit.SaveDir;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static MinionIdentity migrated;
        private static LaunchPad destinationPad;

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
                    case "xspawn":
                    {
                        GameObject go = Kit.SpawnBuilding(p[2], Cell(p[1]), out string fail);
                        r.Check(go != null, "instant " + p[2] + " at " + p[1], fail);
                        yield return Kit.Frames(5);
                        break;
                    }
                    case "xreplace": XReplace(o, r, p); yield return Kit.Frames(5); break;
                    case "xdrop": XDrop(o, r, p); break;
                    case "xwait": yield return XWait(o, r, p); break;
                    case "rocket": yield return Rocket(o, r, int.Parse(p[1])); break;
                    case "wdupe": yield return WalkDupe(o, r, int.Parse(p[1])); break;
                    case "wsite": WSite(o, r, int.Parse(p[1]), p[2]); break;
                    case "save":
                    {
                        string res = SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, true);
                        o.Append("  saved ").Append(res).Append('\n');
                        break;
                    }
                    default: o.Append("  unknown step\n"); break;
                }
                yield return null;
            }
            r.Summary();
        }

        // ------------------------------------------------------------------------------------
        // Tube crossings
        // ------------------------------------------------------------------------------------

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
            GameObject tube = Grid.Objects[cell, (int)ObjectLayer.TravelTubeTile];
            r.Check(tube != null && Grid.HasTube[cell], "tube still in the crossing", "");
            r.Check(Game.Instance.travelTubeSystem.GetNetworkForCell(cell) != null, "tube cell still in a tube network", "");
        }

        // ------------------------------------------------------------------------------------
        // Worlds and rockets
        // ------------------------------------------------------------------------------------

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

        private static string XY(int cell) { Vector2I v = Grid.CellToXY(cell); return v.x + "," + v.y; }

        private static int Cell(string xy) { string[] a = xy.Split(','); return Grid.XYToCell(int.Parse(a[0]), int.Parse(a[1])); }
    }
}
