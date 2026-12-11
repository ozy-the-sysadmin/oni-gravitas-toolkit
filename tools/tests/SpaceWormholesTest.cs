// Space phases 5-6 (WP12-WP14): wormholes and white holes, Probe the Tear, the colony ark.
// Steps, comma-separated. New colony window open: sheet, code, start. In the new colony: place, paths, showentry,
// showexit, build (dig if a pad is entombed), trip0 then tripcheck once through, round then roundcheck, home later,
// ark, claim, collect, probe, send, hold, recall, send, save, finish then finishcheck. After loading the save: loaded,
// arkshow; offload (options off, reload) then off. Game time runs between the go and check steps.
// documentation/space.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Features.Space;
using UnityEngine;

namespace OniTests
{
    public static class SpaceWormholesTest
    {
        private const string SaveName = "SpaceWormholesP6";

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SpaceWormholes", output);
            foreach (string step in (arg ?? "").Split(','))
            {
                IEnumerator e = null;
                switch (step.Trim())
                {
                    case "sheet": Sheet(r); break;
                    case "code": Code(r); break;
                    case "start": NcWindow.Current.StartColony(); r.Info("started"); break;
                    case "place": Place(r); break;
                    case "showentry": ShowMarker(r, false, 0); break;
                    case "showexit": ShowMarker(r, true, 0); break;
                    case "paths": Paths(r); break;
                    case "build": e = Build(r); break;
                    case "trip0": TripGo(r, 0); break;
                    case "trip1": TripGo(r, 1); break;
                    case "tripcheck": TripCheck(r); break;
                    case "round": e = Round(r); break;
                    case "roundcheck": RoundCheck(r); break;
                    case "home": HomeCheck(r); break;
                    case "ark": e = Ark(r); break;
                    case "claim": Claim(r); break;
                    case "collect": e = Collect(r); break;
                    case "probe": e = ProbeStep(r); break;
                    case "send": e = Send(r); break;
                    case "hold": e = Hold(r); break;
                    case "recall": Recall(r); break;
                    case "save": e = SaveColony(r); break;
                    case "finish": Finish(r); break;
                    case "finishcheck": FinishCheck(r); break;
                    case "dig":
                        foreach (Clustercraft craft in Components.Clustercrafts.Items)
                        {
                            if (craft.Status != Clustercraft.CraftStatus.Launching) continue;
                            foreach (var m in craft.ModuleInterface.ClusterModules)
                            {
                                int mc = Grid.PosToCell(m.Get().gameObject);
                                Grid.CellToXY(mc, out int mx, out int my);
                                WorldContainer wc = ClusterManager.Instance.GetWorld(Grid.WorldIdx[mc]);
                                for (int x = mx - 4; x <= mx + 4; x++)
                                    for (int y = my - 2; y < (int)wc.maximumBounds.y; y++)
                                    {
                                        int c = Grid.XYToCell(x, y);
                                        if (Grid.IsValidCell(c) && Grid.Solid[c] && Grid.Objects[c, (int)ObjectLayer.Building] == null)
                                            SimMessages.ReplaceElement(c, SimHashes.Vacuum, null, 0f, 0f, byte.MaxValue, 0);
                                    }
                            }
                            r.Info("dug around " + craft.Name);
                        }
                        break;
                    case "arkshow": Kit.Pause(); DiscoveryEvents.Show(ArkRecord(), Crewed()); break;
                    case "loaded":
                        Kit.Unpause();
                        yield return TestLab.RunFor(2f, 1);
                        r.Equal(2, Data.Count, "wormhole pairs loaded");
                        r.Equal(4, Markers().Count(), "markers rebuilt on load");
                        r.Check(Probe != null && Probe.held.Get() == Crewed(), "probe hold loaded");
                        r.Check(Kit.StatusItems(Crewed().gameObject).Any(s => s.Contains("Lost in time")), "countdown back on load");
                        r.Equal(H(Data.Exit(1)), H(Uncrewed().Location), "rocket still at the white hole");
                        break;
                    case "recrew": BoardCrew(Crewed()); r.Info("crew boarded"); break;
                    case "selectc": SelectCraft(Crewed()); break;
                    case "selectw": SelectCraft(Uncrewed()); break;
                    case "offload":
                        foreach (string id in new[] { "Wormholes", "ProbeTheTear", "SpaceArk" }) TestLab.SetOpt(id + "=false", output);
                        Kit.Pause();
                        r.Info(TestLab.Load(SaveName));
                        break;
                    case "off": e = Off(r); break;
                    case "": break;
                    default: r.Check(false, "unknown step " + step); break;
                }
                while (e != null && e.MoveNext()) yield return e.Current;
            }
            r.Summary();
        }

        // ---- New colony -------------------------------------------------------------------------------------------

        private static void Sheet(Report r)
        {
            NcWindow w = NcWindow.Current;
            if (!r.Require(w != null, "New colony window open")) return;
            r.Info("cluster " + w.Setup.ClusterId + " seed " + w.Setup.Seed + " radius " + w.Setup.Radius);
            w.SpaceSheet.Open();
            w.SpaceSheet.SetStar(StarClass.Yellow);
            w.SpaceSheet.SetEclipses(0);
            w.SpaceSheet.SetFlares(0);
            r.Equal(1, w.SpaceSheet.Draft.Space.Wormholes, "default: one pair");
            w.SpaceSheet.SetWormholes(2);
            r.Equal(2, w.SpaceSheet.Draft.Space.Wormholes, "draft has two pairs");
        }

        private static void Code(Report r)
        {
            NcWindow w = NcWindow.Current;
            if (w.SpaceSheet.IsOpen) w.SpaceSheet.Apply();
            ColonySetup setup = w.Setup;
            r.Equal(2, setup.Space.Wormholes, "applied two pairs");
            foreach (int pairs in new[] { 0, 1, 2 })
            {
                ColonySetup copy = setup.Clone();
                copy.Space.Wormholes = pairs;
                string code = w.Service.ToCode(copy);
                r.Check(ColonyCode.TryParse(code, out ColonySetup parsed, out string error), "code parses (" + pairs + ")", error);
                if (parsed != null)
                {
                    r.Equal(pairs, parsed.Space.Wormholes, "code keeps " + pairs + " pairs");
                    r.Equal(code, w.Service.ToCode(parsed), "code round trip (" + pairs + ")");
                }
            }
        }

        // ---- In game: placement and routing -----------------------------------------------------------------------

        private static string H(AxialI h) => "(" + h.r + "," + h.q + ")";

        private static WormholeData Data => SaveGame.Instance.GetComponent<WormholeData>();

        private static IEnumerable<WormholeMarker> Markers()
        {
            foreach (List<ClusterGridEntity> list in ClusterGrid.Instance.cellContents.Values)
                foreach (ClusterGridEntity e in list)
                    if (e is WormholeMarker m) yield return m;
        }

        private static void Place(Report r)
        {
            r.Require(SpaceColonyData.Instance != null && SpaceColonyData.Instance.HasStar, "colony has a sun");
            r.Equal(2, SpaceColonyData.Instance.wormholePairs, "two pairs asked");
            WormholeData data = Data;
            if (!r.Require(data != null && data.placed, "pairs placed")) return;
            r.Equal(2, data.Count, "two pairs placed");
            AxialI start = Wormholes.StartHex();
            int rings = ClusterGrid.Instance.numRings;
            TemporalTear tear = ClusterManager.Instance.GetComponent<ClusterPOIManager>().GetTemporalTear();
            for (int i = 0; i < data.Count; i++)
            {
                AxialI a = data.Entry(i), b = data.Exit(i);
                int da = AxialUtil.GetDistance(a, start), db = AxialUtil.GetDistance(b, start);
                r.Info("pair " + i + ": wormhole " + H(a) + " (" + da + " from start), white hole " + H(b) + " (" + db + " from start, " + AxialUtil.GetDistance(a, b) + " from its wormhole)");
                r.AtLeast(3, da, "wormhole " + i + " 3+ from the start");
                r.AtLeast(rings / 2, AxialUtil.GetDistance(a, b), "white hole " + i + " half the radius from its wormhole");
                r.Check(db > da, "white hole " + i + " farther from the start than its wormhole");
                r.AtMost(rings - 1, db, "white hole " + i + " within the map's radius of the start");
                r.AtLeast(2, AxialUtil.GetDistance(a, AxialI.ZERO), "wormhole " + i + " off the sun's ring 1");
                if (tear != null) r.AtLeast(2, AxialUtil.GetDistance(b, tear.Location), "white hole " + i + " clear of the Tear");
                foreach (AxialI hex in new[] { a, b })
                {
                    r.Check(ClusterGrid.Instance.GetVisibleEntityOfLayerAtAdjacentCell(hex, EntityLayer.Asteroid) == null
                        && AxialUtil.GetRing(hex, 1).All(n => ClusterGrid.Instance.GetAsteroidAtCell(n) == null), "no asteroid beside " + H(hex));
                }
                SpaceDiscoveriesData discoveries = SpaceDiscoveriesData.Instance;
                if (discoveries != null)
                {
                    foreach (DiscoveryRecord rec in discoveries.Records.Where(x => x.Tier >= 3))
                        r.AtLeast(2, AxialUtil.GetDistance(b, rec.Hex), "white hole " + i + " clear of the far discovery at " + H(rec.Hex));
                }
            }
            r.Equal(4, Markers().Count(), "four markers");
            ManagementMenu.Instance.OpenClusterMap();
        }

        /// <summary>Reveals every hex and selects a mouth of pair <paramref name="pair"/> on the starmap.</summary>
        private static void ShowMarker(Report r, bool exit, int pair)
        {
            foreach (AxialI hex in ClusterGrid.Instance.cellContents.Keys.ToList())
                ClusterGrid.Instance.GetFOWManager().RevealLocation(hex, 0, 0);
            WormholeMarker marker = Markers().FirstOrDefault(m => m.Pair == pair && m.IsExit == exit);
            if (!r.Require(marker != null, "marker found")) return;
            r.Info(marker.Name + ": " + marker.GetComponent<InfoDescription>().description.Replace("\n", " "));
            if (!ManagementMenu.Instance.IsScreenOpen(ClusterMapScreen.Instance)) ManagementMenu.Instance.OpenClusterMap();
            ClusterMapScreen.Instance.SetTargetFocusPosition(marker.Location, 0f);
            ClusterMapSelectTool.Instance.Select(marker.GetComponent<KSelectable>());
            Kit.Pause();
        }

        private static void Paths(Report r)
        {
            foreach (AxialI hex in ClusterGrid.Instance.cellContents.Keys.ToList())
                ClusterGrid.Instance.GetFOWManager().RevealLocation(hex, 0, 0);
            WormholeData data = Data;
            HashSet<AxialI> mouths = new HashSet<AxialI>();
            for (int i = 0; i < data.Count; i++) { mouths.Add(data.Entry(i)); mouths.Add(data.Exit(i)); }
            AxialI start = Wormholes.StartHex();
            GameObject probe = new GameObject("PathProbe");
            probe.SetActive(false);
            ClusterDestinationSelector selector = probe.AddComponent<ClusterDestinationSelector>();
            int checkedPaths = 0, crossing = 0;
            foreach (AxialI hex in ClusterGrid.Instance.cellContents.Keys.ToList())
            {
                if (mouths.Contains(hex) || hex == start) continue;
                List<AxialI> path = ClusterGrid.Instance.GetPath(start, hex, selector, out string _);
                if (path == null) continue;
                checkedPaths++;
                for (int k = 0; k < path.Count - 1; k++) if (mouths.Contains(path[k])) crossing++;
            }
            r.Info(checkedPaths + " paths from the start checked");
            r.AtLeast(50, checkedPaths, "many paths");
            r.Equal(0, crossing, "no path passes through a mouth");
            List<AxialI> toExit = ClusterGrid.Instance.GetPath(start, data.Exit(0), selector, out string reason);
            r.Check(toExit == null, "a white hole is refused as a destination");
            r.Equal((string)WormholeText.WhiteHoleBlocked, reason, "refusal reason");
            r.Check(ClusterGrid.Instance.GetPath(start, data.Entry(0), selector, out string _) != null, "a wormhole is a valid destination");
            r.Check(ClusterGrid.Instance.GetPath(data.Exit(0), start, selector, out string _) != null, "a rocket can leave a white hole");
            UnityEngine.Object.Destroy(probe);
        }

        // ---- Rockets ----------------------------------------------------------------------------------------------

        private static bool HasModule(Clustercraft c, string id) => c.ModuleInterface.ClusterModules.Any(m => m.Get() != null && m.Get().PrefabID().Name == id);

        private static Clustercraft Crewed() => Components.Clustercrafts.Items.FirstOrDefault(c => c != null && HasModule(c, "HabitatModuleSmall"));

        private static Clustercraft Uncrewed() => Components.Clustercrafts.Items.FirstOrDefault(c => c != null && HasModule(c, "RoboPilotModule"));

        private static float Fuel(Clustercraft c) => c.ModuleInterface.BurnableMassRemaining;

        private static IEnumerator Build(Report r)
        {
            WorldContainer start = ClusterManager.Instance.GetStartWorld();
            ClusterManager.Instance.SetActiveWorld(start.id);
            int surface = ClusterManager.Instance.GetRandomSurfaceCell(start.id, 9);
            string[][] stacks =
            {
                new[] { "SolidCargoBaySmall", "RoboPilotModule", "NoseconeBasic" },
                new[] { "SolidCargoBaySmall", "HabitatModuleSmall" },
            };
            DebugHandler.InstantBuildMode = true;
            try
            {
                for (int s = 0; s < stacks.Length; s++)
                {
                    int padCell = Grid.OffsetCell(surface, s == 0 ? -10 : 2, 0);
                    GameObject pad = TestLab.Build("LaunchPad", padCell, new StringBuilder(), "surface");
                    yield return Kit.Frames(5);
                    if (!r.Require(pad != null, "pad " + s)) yield break;
                    GameObject engine = pad.GetComponent<LaunchPad>().AddBaseModule(Assets.GetBuildingDef("CO2Engine"), Assets.GetBuildingDef("CO2Engine").DefaultElements());
                    yield return Kit.Frames(5);
                    GameObject top = engine;
                    foreach (string id in stacks[s])
                    {
                        BuildingDef def = Assets.GetBuildingDef(id);
                        top = top.GetComponent<ReorderableBuilding>().AddModule(def, def.DefaultElements());
                        yield return Kit.Frames(5);
                    }
                    engine.GetComponent<Storage>().AddGasChunk(SimHashes.CarbonDioxide, 5000f, 280f, byte.MaxValue, 0, false);
                }
            }
            finally
            {
                DebugHandler.InstantBuildMode = false;
            }
            yield return Kit.Frames(20);
            Clustercraft w = Uncrewed(), c = Crewed();
            if (!r.Require(w != null && c != null, "two rockets built")) yield break;
            // A Duplicant into the habitat, then both launch.
            WorldContainer interior = BoardCrew(c);
            yield return Kit.Frames(5);
            WormholeData data = Data;
            AxialI entry = data.Entry(0);
            AxialI near = AxialUtil.GetRing(entry, 1).First(n => ClusterGrid.Instance.IsValidCell(n) && ClusterGrid.Instance.GetEntitiesOnCell(n).Count == 0);
            foreach (Clustercraft craft in new[] { w, c })
            {
                craft.ModuleInterface.GetClusterDestinationSelector().SetDestination(near);
                DebugHandler.InstantBuildMode = true;
                craft.Launch(false);
                DebugHandler.InstantBuildMode = false;
            }
            bool[] ok = new bool[1];
            yield return TestLab.RunUntil(() => w.Status == Clustercraft.CraftStatus.InFlight && c.Status == Clustercraft.CraftStatus.InFlight, 300f, ok);
            r.Check(ok[0], "both rockets in flight", w.Status + " / " + c.Status);
            Park(w, near);
            Park(c, AxialUtil.GetRing(near, 1).First(n => ClusterGrid.Instance.GetEntitiesOnCell(n).Count == 0 && n != entry));
        }

        /// <summary>Fills the habitat with breathable air (an instantly built habitat starts as vacuum) and moves a Duplicant to its control station.</summary>
        private static WorldContainer BoardCrew(Clustercraft c)
        {
            WorldContainer interior = c.ModuleInterface.GetInteriorWorld();
            for (int x = (int)interior.minimumBounds.x; x <= (int)interior.maximumBounds.x; x++)
                for (int y = (int)interior.minimumBounds.y; y <= (int)interior.maximumBounds.y; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(cell) && !Grid.Solid[cell] && Grid.Element[cell].id == SimHashes.Vacuum)
                        SimMessages.ReplaceElement(cell, SimHashes.Oxygen, null, 1.5f, 295f, byte.MaxValue, 0);
                }
            GameObject station = Kit.Find("RocketControlStation", interior.id).FirstOrDefault();
            MinionIdentity dupe = Kit.Dupes().First(m => !m.HasTag(GameTags.Minions.Models.Bionic));
            int at = station != null ? Kit.Cell(station) : Grid.PosToCell(interior.minimumBounds + new Vector2(4, 4));
            dupe.transform.SetPosition(Grid.CellToPosCBC(at, Grid.SceneLayer.Move));
            TestLab.FillDupe(dupe);
            Log.Info("test crew: " + dupe.GetProperName() + " into habitat " + interior.id);
            return interior;
        }

        /// <summary>Puts a rocket at a hex, stopped there.</summary>
        private static void Park(Clustercraft craft, AxialI hex)
        {
            craft.Location = hex;
            craft.ModuleInterface.GetClusterDestinationSelector().SetDestination(hex);
        }

        private static int BadPathNotices(Clustercraft craft) =>
            NotificationManager.Instance.notifications.Count(n => n.titleText == (string)STRINGS.MISC.NOTIFICATIONS.BADROCKETPATH.NAME);

        private static string FuelFile => System.IO.Path.Combine(Kit.StateDir, "wormhole-fuel.txt");

        /// <summary>Sends the robo-piloted rocket from beside wormhole <paramref name="pair"/> into it; tripcheck checks the result.</summary>
        private static void TripGo(Report r, int pair)
        {
            Clustercraft w = Uncrewed();
            WormholeData data = Data;
            AxialI entry = data.Entry(pair);
            AxialI near = AxialUtil.GetRing(entry, 1).First(n => ClusterGrid.Instance.IsValidCell(n) && ClusterGrid.Instance.GetEntitiesOnCell(n).Count == 0);
            Park(w, near);
            r.Check(!data.known[pair], "link unknown before the first trip");
            System.IO.File.WriteAllText(FuelFile, pair + " " + Fuel(w).ToString(System.Globalization.CultureInfo.InvariantCulture));
            w.ModuleInterface.GetClusterDestinationSelector().SetDestination(entry);
            r.Info("flying into the wormhole at " + H(entry) + " from " + H(w.Location) + ", speed " + w.Speed.ToString("0.00") + ", fuel " + Fuel(w).ToString("0") + " kg, one hex " + (w.FuelPerDistance * 600f).ToString("0.0") + " kg");
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
        }

        private static void TripCheck(Report r)
        {
            Clustercraft w = Uncrewed();
            WormholeData data = Data;
            string[] saved = System.IO.File.ReadAllText(FuelFile).Split(' ');
            int pair = int.Parse(saved[0]);
            float before = float.Parse(saved[1], System.Globalization.CultureInfo.InvariantCulture);
            AxialI exit = data.Exit(pair);
            float perHex = w.FuelPerDistance * 600f;
            r.Equal(H(exit), H(w.Location), "the rocket came out at the white hole");
            float used = before - Fuel(w);
            r.Info("fuel used " + used.ToString("0.0") + " kg (one hex " + perHex.ToString("0.0") + " kg)");
            r.Near(perHex, used, perHex * 0.05f + 0.5f, "fuel for the one hex into the wormhole only");
            r.Equal(H(exit), H(w.ModuleInterface.GetClusterDestinationSelector().GetDestination()), "one-way trip ends at the white hole");
            r.Check(!w.IsFlightInProgress(), "stopped at the white hole");
            r.Equal(0, BadPathNotices(w), "no bad path notice");
            r.Check(data.known[pair], "link known after the trip");
            r.Check(ClusterGrid.Instance.IsCellVisible(exit), "white hole hex revealed");
            Kit.Pause();
            SelectCraft(w);
        }

        /// <summary>Sends the robo-piloted rocket on a round trip into wormhole 0; roundcheck checks it heads home after.</summary>
        private static IEnumerator Round(Report r)
        {
            Clustercraft w = Uncrewed();
            AxialI entry = Data.Entry(0);
            AxialI near = AxialUtil.GetRing(entry, 1).First(n => ClusterGrid.Instance.IsValidCell(n) && ClusterGrid.Instance.GetEntitiesOnCell(n).Count == 0);
            Park(w, near);
            yield return Kit.Frames(5);
            RocketClusterDestinationSelector selector = w.ModuleInterface.GetClusterDestinationSelector();
            selector.Repeat = true;
            selector.SetDestination(entry);
            r.Info("round trip from " + H(near) + " into " + H(entry) + ", home " + H(Wormholes.StartHex()));
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
        }

        private static void RoundCheck(Report r)
        {
            Clustercraft w = Uncrewed();
            AxialI exit = Data.Exit(0), home = Wormholes.StartHex();
            RocketClusterDestinationSelector selector = w.ModuleInterface.GetClusterDestinationSelector();
            r.Info("at " + H(w.Location) + ", " + AxialUtil.GetDistance(w.Location, exit) + " from the white hole");
            r.Check(AxialUtil.GetDistance(w.Location, exit) <= 2, "the rocket came out at the white hole and left it");
            r.Equal(H(home), H(selector.GetDestination()), "heading home from the white hole");
            r.Check(w.IsFlightInProgress(), "flying");
            r.Equal(0, BadPathNotices(w), "no bad path notice");
            List<AxialI> path = w.GetComponent<ClusterTraveler>().CurrentPath;
            r.Check(path != null && path.Count > 0 && path[path.Count - 1] == home, "its path ends at home", path == null ? "null" : string.Join(" ", path.Select(H)));
            Kit.Pause();
            SelectCraft(w);
        }

        private static void HomeCheck(Report r)
        {
            Clustercraft w = Uncrewed();
            AxialI home = Wormholes.StartHex();
            int left = AxialUtil.GetDistance(w.Location, home), start = AxialUtil.GetDistance(Data.Exit(0), home);
            r.Info("now " + left + " from home (white hole " + start + "), " + w.Status);
            r.Check(w.Status != Clustercraft.CraftStatus.InFlight || left <= start - 3, "the rocket flies home hex by hex");
            List<AxialI> path = w.GetComponent<ClusterTraveler>().CurrentPath;
            r.Check(w.Status != Clustercraft.CraftStatus.InFlight || (path != null && path.Count == left && path[path.Count - 1] == home), "the rest of its path ends at home", path == null ? "null" : path.Count + " hexes");
            w.ModuleInterface.GetClusterDestinationSelector().Repeat = false;
            Kit.Pause();
        }

        // ---- The ark ----------------------------------------------------------------------------------------------

        private static DiscoveryRecord ArkRecord() => SpaceDiscoveriesData.Instance?.Records.FirstOrDefault(x => x.Kind == SpaceArk.Kind);

        private static IEnumerator Ark(Report r)
        {
            DiscoveryRecord ark = ArkRecord();
            if (!r.Require(ark != null, "the colony has an ark")) yield break;
            AxialI start = Wormholes.StartHex();
            int rings = ClusterGrid.Instance.numRings;
            r.Info("ark at " + H(ark.Hex) + " (" + AxialUtil.GetDistance(ark.Hex, start) + " from the start, radius " + rings + "): " + DiscoveryRewards.Describe(ark.Items));
            r.Equal(3, ark.Tier, "ark is tier 3");
            r.AtMost(1, SpaceDiscoveriesData.Instance.Records.Count(x => x.Kind == SpaceArk.Kind), "one ark");
            // Every species in it is absent from the cluster.
            HashSet<Tag> plants = new HashSet<Tag>(Components.Uprootables.Items.Where(p => p != null).Select(p => p.PrefabID()));
            HashSet<Tag> critters = new HashSet<Tag>(Components.Brains.Items.Where(b => b != null && b.HasTag(GameTags.Creature)).Select(b => b.PrefabID()));
            int seeds = 0, eggs = 0;
            foreach (RewardItem item in ark.Items)
            {
                GameObject prefab = Assets.GetPrefab(item.Tag);
                PlantableSeed seed = prefab.GetComponent<PlantableSeed>();
                if (seed != null)
                {
                    seeds++;
                    r.Check(!plants.Contains(seed.PlantID), item.Tag + ": no " + seed.PlantID + " in the cluster");
                    r.Equal(3f, item.Amount, item.Tag + " x3");
                }
                else if (prefab.HasTag(GameTags.Egg))
                {
                    eggs++;
                    Tag baby = prefab.GetDef<IncubationMonitor.Def>().spawnedCreature;
                    Tag adult = Assets.GetPrefab(baby).GetDef<BabyMonitor.Def>()?.adultPrefab ?? baby;
                    r.Check(!critters.Contains(baby) && !critters.Contains(adult), item.Tag + ": no " + adult + " in the cluster");
                    r.Equal(2f, item.Amount, item.Tag + " x2");
                }
            }
            r.AtMost(4, seeds, "at most 4 plant species");
            r.AtMost(2, eggs, "at most 2 critter species");
            r.AtLeast(1, seeds + eggs, "something inside");
            // Reveal, fly the crewed rocket there.
            ClusterGrid.Instance.GetFOWManager().RevealLocation(ark.Hex, 0, 1);
            Clustercraft c = Crewed();
            Park(c, ark.Hex);
            yield return TestLab.RunFor(4f, 1);
            r.Check(ark.State >= DiscoveryState.Identified, "ark identified", ark.State.ToString());
            r.Check(SpaceDiscoveries.CanOpen(ark.Id), "event can open (crew aboard, stopped)");
            r.Check(!DiscoveryEvents.Check(ark, c, new List<MinionIdentity>()).Met, "not met before a cycle parked");
            r.Info(DiscoveryEvents.Check(ark, c, new List<MinionIdentity>()).Line);
            Kit.Pause();
            SpaceDiscoveries.Open(ark.Id);
        }

        private static void Claim(Report r)
        {
            DiscoveryRecord ark = ArkRecord();
            Clustercraft c = Crewed();
            ark.ParkedSeconds = 610f;
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(c, crew);
            r.Check(DiscoveryEvents.Check(ark, c, crew).Met, "met after a cycle parked with a solid cargo bay");
            DiscoveryEvents.Claim(ark, c, null);
            r.Equal(DiscoveryState.Claimed, ark.State, "ark claimed");
            StarmapHexCellInventory inv = ClusterGrid.Instance.AddOrGetHexCellInventory(ark.Hex);
            r.Info("hex inventory: " + string.Join(", ", inv.Items.Select(i => i.ID + " " + i.Mass.ToString("0.#"))));
            r.AtLeast(1, inv.Items.Count(), "seeds and eggs in the hex");
        }

        private static IEnumerator Collect(Report r)
        {
            Clustercraft c = Crewed();
            DiscoveryRecord ark = ArkRecord();
            CargoBayCluster bay = c.GetAllCargoBays().First();
            TreeFilterable filter = bay.GetComponent<TreeFilterable>();
            foreach (RewardItem item in ark.Items)
            {
                GameObject prefab = Assets.GetPrefab(item.Tag);
                Tag category = prefab.HasTag(GameTags.Egg) ? GameTags.Egg : GameTags.Seed;
                filter.AddTagToFilter(item.Tag);
                filter.AddTagToFilter(category);
            }
            // The collectors watch the hex they arrived at (the test teleported the rocket) and react to a change of its contents.
            RocketModuleHexCellCollector.RefreshHexCellInventoryChangeCallbacks(bay.GetSMI<RocketModuleHexCellCollector.Instance>());
            ClusterGrid.Instance.AddOrGetHexCellInventory(ark.Hex).gameObject.Trigger((int)GameHashes.OnStorageChange);
            yield return TestLab.RunFor(60f, 3);
            Storage storage = bay.storage;
            r.Info("cargo bay: " + string.Join(", ", storage.items.Where(i => i != null).Select(i => i.PrefabID().Name + " x" + i.GetComponent<PrimaryElement>().Units)));
            r.AtLeast(1, storage.items.Count, "the cargo bay collected from the ark");
            foreach (GameObject egg in storage.items.Where(i => i != null && i.HasTag(GameTags.Egg)))
            {
                IncubationMonitor.Instance smi = egg.GetSMI<IncubationMonitor.Instance>();
                r.Info(egg.PrefabID().Name + ": state " + smi.GetCurrentState().name + ", viability " + Db.Get().Amounts.Viability.Lookup(egg).value.ToString("0.0")
                    + ", incubation " + Db.Get().Amounts.Incubation.Lookup(egg).value.ToString("0.0"));
            }
            Kit.Pause();
            SelectCraft(c);
        }

        // ---- Probe the Tear ---------------------------------------------------------------------------------------

        private static TemporalTear Tear() => ClusterManager.Instance.GetComponent<ClusterPOIManager>().GetTemporalTear();

        private static ProbeTheTearData Probe => SaveGame.Instance.GetComponent<ProbeTheTearData>();

        private static int Offers() => NotificationManager.Instance.notifications.Count(n => n.titleText == (string)ProbeTheTearText.OfferNotice);

        private static IEnumerator ProbeStep(Report r)
        {
            TemporalTear tear = Tear();
            if (!r.Require(tear != null, "the colony has a Temporal Tear")) yield break;
            Clustercraft c = Crewed();
            ClusterGrid.Instance.GetFOWManager().RevealLocation(tear.Location, 0, 1);
            Park(c, tear.Location);
            yield return TestLab.RunFor(3f, 1);
            r.Check(!tear.IsOpen(), "Tear closed at first");
            r.Equal(0, Offers(), "no offer while the Tear is closed");
            tear.Open();
            yield return TestLab.RunFor(3f, 1);
            r.Equal(1, Offers(), "offer once the Tear is open");
            Kit.Pause();
            ProbeTheTear.ShowOffer(c);
        }

        private static IEnumerator Send(Report r)
        {
            Clustercraft c = Crewed();
            ProbeTheTear.Start(c);
            yield return Kit.Frames(3);
            r.Check(Probe != null && Probe.held.Get() == c, "rocket held");
            r.Check(Kit.StatusItems(c.gameObject).Any(s => s.Contains("Lost in time")), "countdown on the rocket", string.Join(" | ", Kit.StatusItems(c.gameObject)));
            SelectCraft(c);
        }

        private static IEnumerator Hold(Report r)
        {
            Clustercraft c = Crewed();
            AxialI at = c.Location;
            AxialI away = AxialUtil.GetRing(at, 1).First(n => ClusterGrid.Instance.IsValidCell(n) && ClusterGrid.Instance.GetEntitiesOnCell(n).Count == 0);
            c.ModuleInterface.GetClusterDestinationSelector().SetDestination(away);
            yield return TestLab.RunFor(60f, 3);
            r.Equal(at, c.Location, "held: does not move although sent elsewhere");
            r.Check(Kit.StatusItems(c.gameObject).Any(s => s.Contains("Lost in time")), "countdown still shown");
            r.Check(ProbeTheTear.CyclesLeft() < ProbeTheTear.HoldCycles, "countdown runs", ProbeTheTear.CyclesLeft().ToString("0.00"));
            SelectCraft(c);
            yield return Kit.Frames(10);
            TemporalTearSideScreen enter = Kit.SideScreen<TemporalTearSideScreen>();
            r.Check(enter != null && enter.gameObject.activeInHierarchy, "the Tear's own Enter panel still shows for the rocket");
        }

        private static void Recall(Report r)
        {
            Clustercraft c = Crewed();
            ProbeTheTear.EndHold(Probe);
            r.Check(Probe.held.Get() == null, "recalled");
            r.Check(!Probe.done, "a recall gives nothing and allows another try");
            c.ModuleInterface.GetClusterDestinationSelector().SetDestination(c.Location);
        }

        private static IEnumerator SaveColony(Report r)
        {
            Clustercraft w = Uncrewed(), c = Crewed();
            WormholeData data = Data;
            Park(w, data.Exit(1));
            yield return Kit.Frames(5);
            r.Check(Probe != null && Probe.held.Get() == c, "crewed rocket mid-probe for the save");
            r.Equal(data.Exit(1), w.Location, "other rocket parked at a white hole for the save");
            yield return Kit.Frames(10);
            Kit.Pause();
            string path = Kit.SaveDir + SaveName + ".sav";
            SaveLoader.Instance.Save(path, false, false);
            r.Check(System.IO.File.Exists(path), "saved " + path);
        }

        /// <summary>Ends the hold now; the result popup pauses the game, finishcheck checks the rewards after it.</summary>
        private static void Finish(Report r)
        {
            ProbeTheTearData probe = Probe;
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(Crewed(), crew);
            r.Info("crew traits before: " + string.Join(", ", crew.Select(m => m.GetProperName() + " " + SpaceTraits.All.Count(t => SpaceTraits.Has(m.gameObject, t)))));
            probe.since = GameClock.Instance.GetTimeInCycles() - ProbeTheTear.HoldCycles - 0.01f;
            Kit.Unpause();
        }

        private static void FinishCheck(Report r)
        {
            Clustercraft c = Crewed();
            ProbeTheTearData probe = Probe;
            r.Check(probe.done, "probe done");
            r.Check(probe.held.Get() == null, "released");
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(c, crew);
            r.Info("crew traits after: " + string.Join(", ", crew.Select(m => m.GetProperName() + " " + SpaceTraits.All.Count(t => SpaceTraits.Has(m.gameObject, t)))));
            r.Check(crew.All(m => SpaceTraits.All.Any(t => SpaceTraits.Has(m.gameObject, t))), "each crew member has a space trait");
            StarmapHexCellInventory inv = ClusterGrid.Instance.AddOrGetHexCellInventory(Tear().Location);
            r.Info("Tear hex inventory: " + string.Join(", ", inv.Items.Select(i => i.ID + " " + i.Mass.ToString("0.#"))));
            r.Check(inv.Items.Any(i => i.ID == SimHashes.Fullerene.CreateTag()), "Fullerene in the hex");
            WorldContainer interior = c.ModuleInterface.GetInteriorWorld();
            Pickupable artifact = Components.Pickupables.Items.FirstOrDefault(p => p != null && p.HasTag(GameTags.Artifact) && p.GetMyWorldId() == interior.id);
            r.Check(artifact != null, "an artifact in the cabin", artifact == null ? "" : artifact.PrefabID().Name);
            r.Equal(0, Offers(), "no second offer");
            r.Check(!Kit.StatusItems(c.gameObject).Any(s => s.Contains("Lost in time")), "countdown gone");
        }

        // ---- Loaded with the options off --------------------------------------------------------------------------

        private static IEnumerator Off(Report r)
        {
            r.Equal(0, Markers().Count(), "no wormhole markers with the option off");
            Clustercraft c = Crewed();
            Clustercraft w = Uncrewed();
            r.Check(c != null && w != null, "both rockets loaded");
            r.Check(Probe != null && !Probe.done, "probe record kept, no reward given");
            r.Info("held after turning the option off: " + (Probe.held.Get() == null ? "released" : "kept, inert"));
            r.Check(!Kit.StatusItems(c.gameObject).Any(s => s.Contains("Lost in time")), "no countdown with the option off");
            AxialI at = c.Location;
            AxialI away = AxialUtil.GetRing(at, 1).First(n => ClusterGrid.Instance.IsValidCell(n) && ClusterGrid.Instance.GetEntitiesOnCell(n).Count == 0);
            c.ModuleInterface.GetClusterDestinationSelector().SetDestination(away);
            yield return TestLab.RunFor(20f, 3);
            r.Check(c.IsFlightInProgress(), "the probed rocket is free and flies away", c.GetComponent<ClusterTraveler>().GetMoveProgress().ToString("0.00"));
            r.Check(w.Status == Clustercraft.CraftStatus.InFlight, "rocket at the white hole hex still in space", w.Status.ToString());
            SelectCraft(w);
        }

        private static void SelectCraft(Clustercraft craft)
        {
            if (craft == null) return;
            if (!ManagementMenu.Instance.IsScreenOpen(ClusterMapScreen.Instance)) ManagementMenu.Instance.OpenClusterMap();
            ClusterMapScreen.Instance.SetTargetFocusPosition(craft.Location, 0f);
            ClusterMapSelectTool.Instance.Select(craft.GetComponent<KSelectable>());
        }
    }
}
