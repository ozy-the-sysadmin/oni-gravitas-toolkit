// Release-checklist "open test items" that need a Spaced Out colony (B5_E1_SO.sav, all DLCs), 2026-11-26.
// arg: ';'-separated steps; each step reports and checks what it saw. Nothing is saved.
//   pod                      Printing Pod choice counts: for several DupeGenerationPodDuplicants / ...PodCarePackages settings,
//                            a fresh offer has the expected numbers of cards, all on screen; with 6 Duplicants the 6th card is
//                            chosen and printed. Options restored.
//   pips:setup:<n>           n Pips and 8 Mealwood seeds in a carved arena with a dirt floor (left of the start base)
//   pips:watch:<s>:<k>       speed 3 until the "Pip Planted a Seed" notice counts k plantings (or s real seconds)
//   pips:notes               the notice group: count, tooltip lines, then a click per planting: each selects another new plant
//   rocket                   a launch pad with a CO2 engine and a small habitat on the start asteroid (landed)
//   rename                   RenameAsteroids with a rocket: the asteroid renamed from the starmap; the rocket and its interior
//                            keep the game's naming (no pencil change, game's character limit), the rocket can still be renamed;
//                            texts that name the rocket's location read the new asteroid name
//   remote:setup             a Remote Worker Dock and a ripe Mealwood in a planter inside the habitat, a powered Remote
//                            Controller next to the Printing Pod, linked to that dock through the controller's side screen
//   remote:watch:<s>         speed 3 until the interior's plant is harvested by the Remote Worker (or s real seconds)
//   flydo:setup              a Flydo and a Carrying Booster near the Printing Pod; the booster chosen in the Flydo's slot
//   flydo:watch:<s>          speed 3 until the booster is installed (or s real seconds); who carried it
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using UnityEngine;

namespace OniTests
{
    public static class OpenItems
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string PipTitle = "Pip Planted a Seed";

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("OpenItems " + arg, o);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0])
                {
                    case "pod": e = Pod(o, r); break;
                    case "pips": e = Pips(p, o, r); break;
                    case "rocket": e = Rocket(o, r, p.Length > 1 && p[1] == "new"); break;
                    case "interior": Interior(o); break;
                    case "run": e = RunUntil(() => false, float.Parse(p[1], Inv), new bool[1]); break;
                    case "rename": e = Rename(o, r); break;
                    case "remote": e = Remote(p, o, r); break;
                    case "flydo": e = Flydo(p, o, r); break;
                    case "geo": e = Geo(p, o, r); break;
                    case "bpnames":
                    {
                        // Blueprints: names of buildings and technologies come without the game's link markup (the
                        // viewer's texts are plain). Run before anything researches everything.
                        var bp = new GravitasToolkit.Features.Blueprints.Blueprint { Name = "Names", Width = 4, Height = 3, SavedCycle = 1 };
                        bp.Parts.Add(new GravitasToolkit.Features.Blueprints.BlueprintPart { PrefabId = "AdvancedResearchCenter", X = 0, Y = 0, Materials = new[] { "Copper" } });
                        bp.Parts.Add(new GravitasToolkit.Features.Blueprints.BlueprintPart { PrefabId = "Tile", X = 0, Y = 0, Materials = new[] { "Granite" } });
                        bp.Touch();
                        var a = GravitasToolkit.Features.Blueprints.BlueprintAnalysis.For(bp);
                        foreach (var part in a.Parts) o.Append("  part ").Append(part.Part.PrefabId).Append(": name '").Append(part.DisplayName).Append("' tech '").Append(part.TechName).Append("'\n");
                        foreach (var line in a.Availability) o.Append("  line: ").Append(line.Text).Append('\n');
                        r.Check(a.Parts.All(x => (x.DisplayName ?? "").IndexOf("<link", StringComparison.Ordinal) < 0 && (x.TechName ?? "").IndexOf("<link", StringComparison.Ordinal) < 0)
                            && a.Availability.All(x => (x.Text ?? "").IndexOf("<link", StringComparison.Ordinal) < 0), "no link markup in blueprint names and notes");
                        r.Check(a.Parts.Any(x => !string.IsNullOrEmpty(x.TechName)), "an unresearched part was found (the check means something)");
                        break;
                    }
                    case "base":
                    {
                        // A base-game (no Spaced Out) colony, in the colony: every feature in its expected state.
                        r.Check(Game.Instance != null && !DlcManager.IsExpansion1Active() && !DlcManager.FeatureClusterSpaceEnabled(), "base-game colony loaded",
                            "DLCs: " + string.Join(",", DlcManager.GetActiveDLCIds().ToArray()));
                        foreach (Feature f in FeatureRegistry.All)
                        {
                            if (f.Broken || (f.Wanted && !f.Active)) o.Append("  feature ").Append(f.Id).Append(" wanted=").Append(f.Wanted).Append(" active=").Append(f.Active).Append(" broken=").Append(f.Broken).Append('\n');
                        }
                        r.Check(!FeatureRegistry.All.Any(f => f.Broken), "no feature broken");
                        var ast = UnityEngine.Object.FindObjectsByType<AsteroidGridEntity>(FindObjectsSortMode.None);
                        r.Check(ast.All(a => a.GetComponent<AsteroidNameHolder>() == null), "no asteroid name holder (renaming is Spaced Out only)", ast.Length + " asteroid entities");
                        r.Check(Kit.Feature("AchievementTracker").Active, "achievement tracker active");
                        o.Append("  worlds ").Append(ClusterManager.Instance.WorldContainers.Count()).Append(", Duplicants ").Append(Components.LiveMinionIdentities.Count).Append(", cycle ").Append(GameClock.Instance.GetCycle() + 1).Append('\n');
                        break;
                    }
                    case "clean":
                        foreach (RemoteWorkTerminal t in UnityEngine.Object.FindObjectsByType<RemoteWorkTerminal>(FindObjectsSortMode.None)) Util.KDestroyGameObject(t.gameObject);
                        yield return Kit.Frames(3);
                        break;
                    default: r.Check(false, "known step " + step); break;
                }
                if (e != null) yield return e;
            }
            if (SpeedControlScreen.Instance != null) Kit.Pause();
            r.Summary();
        }

        // ================================================================== helpers

        private static void SetOption(string name, object value)
        {
            PropertyInfo prop = typeof(Options).GetProperty(name);
            prop.SetValue(Options.Instance, value);
            FeatureRegistry.ApplyOptions();
        }

        private static IEnumerator RunUntil(Func<bool> done, float maxReal, bool[] ok, int speed = 2)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
            Kit.Unpause();
            yield return Kit.Until(done, maxReal, ok);
            Kit.Pause();
            SpeedControlScreen.Instance.SetSpeed(0);
        }

        private static GameObject Spawn(string id, int cell, Grid.SceneLayer layer = Grid.SceneLayer.Creatures)
        {
            GameObject go = GameUtil.KInstantiate(Assets.GetPrefab(new Tag(id)), Grid.CellToPosCBC(cell, layer), layer);
            go.SetActive(true);
            return go;
        }

        private static GameObject BuildAt(string defId, int cell, out string fail, bool checkPlace = true)
        {
            BuildingDef def = Assets.GetBuildingDef(defId);
            fail = null;
            if (checkPlace && !def.IsValidPlaceLocation(null, cell, Orientation.Neutral, out fail)) return null;
            // The first "plastic" is Visco-Gel, solid only below -30 C: a building made of it melts at once.
            Tag[] mats = def.DefaultElements().Select(t => t == SimHashes.SolidViscoGel.CreateTag() ? SimHashes.Polypropylene.CreateTag() : t).ToArray();
            return def.Build(cell, Orientation.Neutral, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
        }

        /// <summary>A Dev Generator (builds anywhere) just above the building, wired straight down to its power input.</summary>
        private static IEnumerator PowerAbove(GameObject b, StringBuilder o)
        {
            Building bd = b.GetComponent<Building>();
            int input = bd.GetPowerInputCell();
            Vector2I ixy = Grid.CellToXY(input);
            int top = int.MinValue;
            foreach (int c in bd.PlacementCells) top = Math.Max(top, Grid.CellToXY(c).y);
            int genCell = Grid.XYToCell(ixy.x, top + 1);
            GameObject g = BuildAt("DevGenerator", genCell, out string fail);
            if (g == null) { o.Append("  no Dev Generator above ").Append(b.GetProperName()).Append(": ").Append(fail).Append('\n'); yield break; }
            yield return Kit.Frames(3);
            var path = new List<int>();
            for (int y = top + 1; y >= ixy.y; y--) path.Add(Grid.XYToCell(ixy.x, y));
            yield return Kit.DragUtility("Wire", path);
            yield return Kit.Frames(5);
            o.Append("  ").Append(b.GetProperName()).Append(" powered from above: wire at input ").Append(Grid.Objects[input, (int)ObjectLayer.Wire] != null).Append('\n');
        }

        /// <summary>A Dev Generator a few cells beside the building on its row, wired to its power input (camera must show both).</summary>
        private static IEnumerator Power(GameObject b, StringBuilder o)
        {
            Building bd = b.GetComponent<Building>();
            int input = bd.GetPowerInputCell();
            Vector2I bxy = Grid.CellToXY(bd.GetCell());
            Vector2I ixy = Grid.CellToXY(input);
            BuildingDef gen = Assets.GetBuildingDef("DevGenerator");
            int genCell = -1;
            foreach (int dx in new[] { -3, -4, -5, 3, 4, 5, -6, 6 })
            {
                int c = Grid.XYToCell(bxy.x + dx, bxy.y);
                if (gen.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) && gen.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _)) { genCell = c; break; }
            }
            if (genCell < 0) { o.Append("  no room for a Dev Generator beside ").Append(b.GetProperName()).Append('\n'); yield break; }
            GameObject g = BuildAt("DevGenerator", genCell, out _, false);
            yield return Kit.Frames(3);
            int outCell = g.GetComponent<Building>().GetPowerOutputCell();
            Vector2I oxy = Grid.CellToXY(outCell);
            var path = new List<int>();
            int step = ixy.x >= oxy.x ? 1 : -1;
            for (int x = oxy.x; x != ixy.x + step; x += step) path.Add(Grid.XYToCell(x, oxy.y));
            int vstep = ixy.y >= oxy.y ? 1 : -1;
            for (int y = oxy.y + vstep; ixy.y != oxy.y && y != ixy.y + vstep; y += vstep) path.Add(Grid.XYToCell(ixy.x, y));
            yield return Kit.DragUtility("Wire", path);
            yield return Kit.Frames(5);
            o.Append("  ").Append(b.GetProperName()).Append(" powered: wire at input ").Append(Grid.Objects[input, (int)ObjectLayer.Wire] != null).Append('\n');
        }

        private static int PodCell() => Components.Telepads.Count > 0 ? Grid.PosToCell(Components.Telepads[0]) : -1;

        private static void Carve(int x0, int y0, int w, int h, SimHashes floor)
        {
            for (int x = x0 - 1; x <= x0 + w; x++)
            {
                for (int y = y0 - 1; y <= y0 + h; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell)) continue;
                    bool inside = x >= x0 && x < x0 + w && y >= y0 && y < y0 + h;
                    SimMessages.ReplaceAndDisplaceElement(cell, inside ? SimHashes.Oxygen : (y == y0 - 1 ? floor : SimHashes.Granite),
                        CellEventLogger.Instance.SandBoxTool, inside ? 1f : 1000f, 293f);
                    Grid.Reveal(cell, byte.MaxValue, true);
                }
            }
        }

        // ================================================================== Printing Pod choice counts

        private static IEnumerator Pod(StringBuilder o, Report r)
        {
            if (!r.Require(Components.Telepads.Count > 0, "a Printing Pod")) yield break;
            Options opt = Options.Instance;
            int d0 = opt.DupeGenerationPodDuplicants, p0 = opt.DupeGenerationPodCarePackages;
            bool packagesOn = CustomGameSettings.Instance.GetCurrentQualitySetting(Klei.CustomSettings.CustomGameSettingConfigs.CarePackages).id == "Enabled";
            o.Append("  care packages in this colony: ").Append(packagesOn).Append('\n');
            ImmigrantScreen.InitializeImmigrantScreen(Components.Telepads[0]);
            yield return Kit.Frames(15);
            ImmigrantScreen screen = ImmigrantScreen.instance;
            if (!r.Require(screen != null && screen.isActiveAndEnabled, "pod screen open")) yield break;
            int[][] cases = { new[] { 6, 0 }, new[] { 0, 4 }, new[] { 5, 1 }, new[] { 2, 2 }, new[] { 1, 0 }, new[] { 6, 4 }, new[] { 0, 0 } };
            try
            {
                foreach (int[] k in cases)
                {
                    SetOption("DupeGenerationPodDuplicants", k[0]);
                    SetOption("DupeGenerationPodCarePackages", k[1]);
                    screen.DebugShuffleOptionsInstant();
                    yield return Kit.Frames(10);
                    var live = screen.containers.Where(c => c != null && c.GetGameObject() != null).ToList();
                    int dupes = live.Count(c => c is CharacterContainer), packs = live.Count(c => c is CarePackageContainer);
                    // The feature's rule (DupeGenerationFeature.InitializeContainers_Prefix).
                    string want;
                    if (k[0] == 0 && k[1] == 0)
                    {
                        want = "game rule: 4 cards (3 or 2 Duplicants)";
                        r.Check(dupes + packs == (packagesOn ? 4 : 3) && dupes >= 2, "0/0: " + want, dupes + " Duplicants, " + packs + " packages");
                    }
                    else
                    {
                        // Expected, from the option texts: Duplicants first within 6 cards; packages 0 = the game's odds (1 or 2).
                        int wd, wpMin, wpMax;
                        if (!packagesOn)
                        {
                            wd = k[0] > 0 ? Math.Min(k[0], 6) : 3;
                            wpMin = wpMax = 0;
                        }
                        else if (k[1] > 0)
                        {
                            wd = Math.Min(k[0] > 0 ? k[0] : Math.Max(1, 4 - k[1]), 6);
                            wpMin = wpMax = Math.Min(k[1], 6 - wd);
                        }
                        else
                        {
                            wd = Math.Min(k[0], 6);
                            wpMin = Math.Min(1, 6 - wd);
                            wpMax = Math.Min(2, 6 - wd);
                        }
                        r.Check(dupes == wd && packs >= wpMin && packs <= wpMax,
                            k[0] + "/" + k[1] + ": " + wd + " Duplicants, " + (wpMin == wpMax ? wpMin.ToString(Inv) : wpMin + "-" + wpMax) + " packages",
                            dupes + " Duplicants, " + packs + " packages");
                    }
                    // Every card on screen and not overlapping the next.
                    var rects = live.Select(c => ScreenRect(c.GetGameObject().transform as RectTransform)).OrderBy(x => x.xMin).ToList();
                    bool onScreen = rects.All(x => x.xMin >= -1 && x.xMax <= Screen.width + 1 && x.yMin >= -1 && x.yMax <= Screen.height + 1);
                    bool apart = true;
                    for (int i = 1; i < rects.Count; i++) apart &= rects[i].xMin >= rects[i - 1].xMax - 2f;
                    float scale = screen.containerParent.transform.localScale.x;
                    o.Append("  ").Append(k[0]).Append('/').Append(k[1]).Append(": cards ").Append(string.Join(" ", rects.Select(x => x.xMin.ToString("F0", Inv) + "-" + x.xMax.ToString("F0", Inv)).ToArray()))
                        .Append(" row scale ").Append(scale.ToString("F2", Inv)).Append('\n');
                    r.Check(onScreen && apart, k[0] + "/" + k[1] + ": every card on screen, side by side");
                    if (k[0] == 6 && k[1] == 0)
                    {
                        // Choose the last card and print it.
                        CharacterContainer last = live.OfType<CharacterContainer>().OrderBy(c => ScreenRect(c.transform as RectTransform).xMin).Last();
                        int before = Components.LiveMinionIdentities.Count;
                        string name = last.stats.Name;
                        last.SelectDeliverable();
                        yield return Kit.Frames(3);
                        r.Check(screen.selectedDeliverables.Count == 1, "the 6th card can be chosen");
                        screen.OnProceed();
                        Kit.Unpause();
                        bool[] ok = new bool[1];
                        yield return Kit.Until(() => Components.LiveMinionIdentities.Count > before, 20f, ok);
                        Kit.Pause();
                        r.Check(ok[0] && Components.LiveMinionIdentities.Items.Any(m => m.GetProperName() == name), "the chosen 6th Duplicant is printed", name);
                        Immigration.Instance.timeBeforeSpawn = 0f;
                        ImmigrantScreen.InitializeImmigrantScreen(Components.Telepads[0]);
                        yield return Kit.Frames(15);
                    }
                }
            }
            finally
            {
                SetOption("DupeGenerationPodDuplicants", d0);
                SetOption("DupeGenerationPodCarePackages", p0);
                if (ImmigrantScreen.instance != null) ImmigrantScreen.instance.Show(false);
            }
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            if (rt == null) return new Rect();
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x), Screen.height - Mathf.Min(a.y, b.y));
        }

        // ================================================================== Pips

        private static List<GameObject> PipList() => Components.Brains.Items.Where(b => b != null && b.PrefabID().Name == "Squirrel" && b.GetMyWorldId() == 0).Select(b => b.gameObject).ToList();

        private static NotificationScreen.Entry PipEntry()
        {
            NotificationScreen s = NotificationScreen.Instance;
            if (s == null) return null;
            foreach (var kv in s.entriesByMessage) if (kv.Key == PipTitle && kv.Value != null) return kv.Value;
            return null;
        }

        private static readonly List<GameObject> arenaPips = new List<GameObject>();

        private static IEnumerator Pips(string[] p, StringBuilder o, Report r)
        {
            int pod = PodCell();
            Vector2I pc = Grid.CellToXY(pod);
            int x0 = pc.x - 40, y0 = pc.y - 1, w = 24, h = 6;
            switch (p[1])
            {
                case "setup":
                {
                    Carve(x0, y0, w, h, SimHashes.Dirt);
                    yield return Kit.Frames(10);
                    int n = int.Parse(p[2]);
                    for (int i = 0; i < n; i++) Spawn("Squirrel", Grid.XYToCell(x0 + 4 + i * 4, y0));
                    for (int i = 0; i < 8; i++)
                    {
                        GameObject seed = Spawn("BasicSingleHarvestPlantSeed", Grid.XYToCell(x0 + 1 + i * 3, y0), Grid.SceneLayer.Ore);
                    }
                    yield return Kit.Frames(5);
                    foreach (GameObject pip in PipList())
                    {
                        var mon = pip.GetSMI<SeedPlantingMonitor.Instance>();
                        if (mon != null) mon.nextSearchTime = 0f;
                    }
                    o.Append("  arena ").Append(x0).Append(',').Append(y0).Append(' ').Append(w).Append('x').Append(h).Append(", Pips on the asteroid: ").Append(PipList().Count).Append('\n');
                    r.Check(PipList().Count >= n, n + " Pips");
                    break;
                }
                case "watch":
                {
                    int want = int.Parse(p[3]);
                    bool[] ok = new bool[1];
                    float t0 = Time.realtimeSinceStartup;
                    yield return RunUntil(() => (PipEntry()?.notifications.Count ?? 0) >= want, float.Parse(p[2], Inv), ok);
                    int planted = Kit.Find("BasicSingleHarvestPlant", 0).Count(g => In(g, x0, y0, w, h));
                    o.Append("  after ").Append((Time.realtimeSinceStartup - t0).ToString("F0", Inv)).Append(" s: notice count ").Append(PipEntry()?.notifications.Count ?? 0)
                        .Append(", Mealwood planted in the arena ").Append(planted).Append('\n');
                    r.Check(ok[0], "notice counts " + want + " plantings");
                    break;
                }
                case "notes":
                {
                    NotificationScreen.Entry e = PipEntry();
                    if (!r.Require(e != null, "a Pip notice is shown")) break;
                    int count = e.notifications.Count;
                    string label = e.label != null ? string.Join(" | ", Kit.Texts(e.label).ToArray()) : "-";
                    Notification n0 = e.notifications[0];
                    string tip = n0.ToolTip(e.notifications, n0.tooltipData);
                    o.Append("  label \"").Append(label).Append("\" count ").Append(count).Append("\n  tooltip: ").Append(tip.Replace("\n", " / ")).Append('\n');
                    r.Check(label.Contains(count.ToString(Inv)) || count == 1, "the label shows the count", label);
                    var plants = new HashSet<GameObject>(e.notifications.Where(n => n.clickFocus != null).Select(n => n.clickFocus.gameObject));
                    r.Equal(count, plants.Count, "one notice per distinct plant");
                    r.Check(plants.All(g => g.HasTag(GameTags.Plant)), "each notice points at a plant");
                    // Clicks: each visits another new plant (clear-on-click removes the visited one).
                    var visited = new List<GameObject>();
                    for (int i = 0; i < count; i++)
                    {
                        NotificationScreen.Entry cur = PipEntry();
                        if (cur == null) break;
                        NotificationScreen.Instance.OnClick(cur);
                        yield return Kit.Frames(5);
                        GameObject sel = Kit.Selected;
                        visited.Add(sel);
                        o.Append("  click ").Append(i + 1).Append(": ").Append(sel == null ? "nothing" : sel.GetProperName() + " cell " + Grid.PosToCell(sel)).Append('\n');
                    }
                    r.Check(visited.Count == count && visited.All(g => g != null && plants.Contains(g)) && visited.Distinct().Count() == count, "clicks visit every new plant once");
                    r.Check(PipEntry() == null, "the notice is gone once every plant was visited");
                    Kit.Deselect();
                    break;
                }
                default: r.Check(false, "known pips step"); break;
            }
        }

        private static bool In(GameObject g, int x0, int y0, int w, int h)
        {
            Vector2I xy = Grid.CellToXY(Grid.PosToCell(g));
            return xy.x >= x0 && xy.x < x0 + w && xy.y >= y0 - 1 && xy.y < y0 + h;
        }

        // ================================================================== rocket

        private static Clustercraft Craft() => Components.Clustercrafts.Items.LastOrDefault(c => c != null && c.ModuleInterface.GetInteriorWorld() != null);

        private static void Interior(StringBuilder o)
        {
            WorldContainer w = Craft()?.ModuleInterface.GetInteriorWorld();
            if (w == null) { o.Append("  no interior\n"); return; }
            var counts = new Dictionary<string, int>();
            for (int y = (int)w.minimumBounds.y; y <= (int)w.maximumBounds.y; y++)
            {
                for (int x = (int)w.minimumBounds.x; x <= (int)w.maximumBounds.x; x++)
                {
                    int c = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(c) || Grid.WorldIdx[c] != w.id) continue;
                    string k = Grid.Element[c].id + (Grid.Solid[c] ? "#" : "") + "@" + (Grid.Temperature[c] - 273.15f).ToString("F0", Inv);
                    counts[k] = counts.TryGetValue(k, out int n) ? n + 1 : 1;
                }
            }
            o.Append("  interior ").Append(w.id).Append(" cells: ").Append(string.Join(", ", counts.OrderByDescending(kv => kv.Value).Take(12).Select(kv => kv.Key + "=" + kv.Value).ToArray())).Append('\n');
        }

        private static IEnumerator Rocket(StringBuilder o, Report r, bool fresh)
        {
            if (!fresh && Craft() != null) { o.Append("  rocket exists\n"); yield break; }
            WorldContainer start = ClusterManager.Instance.GetWorld(0);
            bool ib = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;
            LaunchPad pad = null;
            for (int i = 0; i < 60 && pad == null; i++)
            {
                int c = ClusterManager.Instance.GetRandomSurfaceCell(start.id, 9);
                if (c < 0) continue;
                Vector2I xy = Grid.CellToXY(c);
                GameObject padGo = BuildAt("LaunchPad", Grid.XYToCell(xy.x - 4, xy.y), out _);
                if (padGo != null) pad = padGo.GetComponent<LaunchPad>();
            }
            if (!r.Require(pad != null, "launch pad built")) { DebugHandler.InstantBuildMode = ib; yield break; }
            yield return Kit.Frames(5);
            BuildingDef engineDef = Assets.GetBuildingDef("CO2Engine");
            BuildingDef habitatDef = Assets.GetBuildingDef("HabitatModuleSmall");
            GameObject engine = pad.AddBaseModule(engineDef, engineDef.DefaultElements().ToArray());
            yield return Kit.Frames(5);
            engine.GetComponent<ReorderableBuilding>().AddModule(habitatDef, habitatDef.DefaultElements().ToArray());
            yield return Kit.Frames(30);
            DebugHandler.InstantBuildMode = ib;
            Clustercraft craft = Craft();
            WorldContainer interior = craft != null ? craft.ModuleInterface.GetInteriorWorld() : null;
            o.Append("  rocket '").Append(craft?.Name).Append("' status ").Append(craft?.Status).Append(", interior world ").Append(interior != null ? interior.id.ToString(Inv) : "none")
                .Append(" parent ").Append(interior != null ? interior.ParentWorldId.ToString(Inv) : "-").Append('\n');
            r.Check(interior != null, "rocket with a habitat interior");
        }

        // ================================================================== RenameAsteroids with a rocket

        private static IEnumerator Rename(StringBuilder o, Report r)
        {
            Clustercraft craft = Craft();
            if (!r.Require(craft != null, "a rocket (run 'rocket' first)")) yield break;
            WorldContainer interior = craft.ModuleInterface.GetInteriorWorld();
            AsteroidGridEntity ceres = ClusterManager.Instance.GetWorld(0).GetComponent<AsteroidGridEntity>();
            string original = ceres.Name;
            ManagementMenu.Instance.OpenClusterMap();
            yield return Kit.Frames(10);
            try
            {
                // 1. The asteroid, renamed as a player does: select on the starmap, type in the title bar.
                ClusterMapSelectTool.Instance.Select(ceres.GetComponent<KSelectable>(), true);
                yield return Kit.Frames(8);
                EditableTitleBar title = DetailsScreen.Instance.TabTitle;
                r.Check(title.inputField.characterLimit == RenameAsteroids.MaxLength, "asteroid: title limited to " + RenameAsteroids.MaxLength, "limit " + title.inputField.characterLimit);
                title.OnEndEdit("Frostbite Rock");
                yield return Kit.Frames(5);
                r.Equal("Frostbite Rock", ceres.Name, "asteroid renamed");
                // 2. The rocket: the game's own rename, with the game's limit, untouched by the asteroid's.
                ClusterMapSelectTool.Instance.Select(craft.GetComponent<KSelectable>(), true);
                yield return Kit.Frames(8);
                title = DetailsScreen.Instance.TabTitle;
                int rocketLimit = title.inputField.characterLimit;
                o.Append("  rocket title limit ").Append(rocketLimit).Append(" (asteroid ").Append(RenameAsteroids.MaxLength).Append(")\n");
                r.Check(rocketLimit != RenameAsteroids.MaxLength, "rocket: the game's character limit, not the asteroid's");
                string longName = "Rocket With A Rather Long Name 12";
                title.OnEndEdit(longName);
                yield return Kit.Frames(5);
                o.Append("  rocket name now '").Append(craft.Name).Append("', interior '").Append(interior.GetProperName()).Append("'\n");
                r.Check(craft.Name == longName || craft.Name.StartsWith("Rocket With A Rather Long Name"), "rocket renamed by the game's path", craft.Name);
                r.Equal("Frostbite Rock", ceres.Name, "asteroid keeps its new name after the rocket rename");
                r.Check(interior.GetComponent<AsteroidNameHolder>() == null, "the interior has no asteroid name holder");
                r.Check(!RenameAsteroids.CustomNames.Keys.Any(k => k != null && k.gameObject == craft.gameObject), "the rocket is not in the asteroid names");
                // 3. Where the rocket's location is named: its current asteroid by AsteroidGridEntity.Name.
                ClusterGridEntity at = ClusterGrid.Instance.GetVisibleEntityOfLayerAtCell(craft.Location, EntityLayer.Asteroid);
                string atName = at is AsteroidGridEntity age ? age.Name : at?.GetProperName();
                o.Append("  rocket location ").Append(craft.Location).Append(" named '").Append(atName).Append("'; interior parent world ").Append(interior.ParentWorldId)
                    .Append(" '").Append(ClusterManager.Instance.GetWorld(interior.ParentWorldId).GetProperName()).Append("'\n");
                r.Equal("Frostbite Rock", atName, "the rocket's location reads the new name");
                r.Equal("Frostbite Rock", ClusterManager.Instance.GetWorld(interior.ParentWorldId).GetProperName(), "the interior's parent world shows the new name");
                // 4. The interior selected in the world selector: no asteroid pencil.
                ManagementMenu.Instance.CloseAll();
                ClusterManager.Instance.SetActiveWorld(interior.id);
                yield return Kit.Frames(8);
                GameObject hab = craft.ModuleInterface.ClusterModules.Select(m => m.Get()).FirstOrDefault(m => m != null && m.GetComponent<ClustercraftExteriorDoor>() != null)?.gameObject;
                o.Append("  active world ").Append(ClusterManager.Instance.activeWorldId).Append(" (interior ").Append(interior.id).Append(")\n");
                ClusterManager.Instance.SetActiveWorld(0);
                yield return Kit.Frames(5);
            }
            finally
            {
                ceres.GetComponent<AsteroidNameHolder>()?.SetCustomName(original);
                ManagementMenu.Instance.CloseAll();
                Kit.Deselect();
            }
            r.Equal(original, ceres.Name, "asteroid name restored");
        }

        // ================================================================== remote work into the rocket interior

        private static int FindFloorCell(WorldContainer w, BuildingDef def, int skipX = int.MinValue)
        {
            for (int y = (int)w.minimumBounds.y; y <= (int)w.maximumBounds.y; y++)
            {
                for (int x = (int)w.minimumBounds.x; x <= (int)w.maximumBounds.x; x++)
                {
                    if (Math.Abs(x - skipX) < 3) continue;
                    int c = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(c) && Grid.WorldIdx[c] == w.id && def.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _)
                        && def.IsValidPlaceLocation(null, c, Orientation.Neutral, out _))
                    {
                        return c;
                    }
                }
            }
            return -1;
        }

        /// <summary>
        /// Nearest cell to `near` where the building stands on a floor in open air (every cell of it gas) and a
        /// Duplicant of that world can walk to it; -1 if none within radius.
        /// </summary>
        private static int OpenFloorNear(string defId, int near, int radius, bool reachable = true)
        {
            BuildingDef def = Assets.GetBuildingDef(defId);
            int world = Grid.WorldIdx[near];
            Navigator nav = !reachable ? null : Kit.Dupes().Where(m => m.GetMyWorldId() == world).Select(m => m.GetComponent<Navigator>()).FirstOrDefault(n => n != null);
            Vector2I c0 = Grid.CellToXY(near);
            int best = -1, bestD = int.MaxValue;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int c = Grid.XYToCell(c0.x + dx, c0.y + dy);
                    if (!Grid.IsValidCell(c) || Grid.WorldIdx[c] != world) continue;
                    int d = Math.Abs(dx) + Math.Abs(dy);
                    if (d >= bestD || Math.Abs(dx) < 3 && Math.Abs(dy) < 3) continue;
                    bool open = true;
                    for (int w = 0; w < def.WidthInCells && open; w++)
                        for (int h = 0; h < def.HeightInCells && open; h++)
                        {
                            int b = Grid.OffsetCell(c, w - (def.WidthInCells - 1) / 2, h);
                            open = Grid.IsValidCell(b) && Grid.Element[b].IsGas && Grid.Objects[b, (int)ObjectLayer.Building] == null;
                        }
                    if (!open || !Grid.Solid[Grid.CellBelow(c)]) continue;
                    if (!def.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) || !def.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _)) continue;
                    if (nav != null && !nav.CanReach(c)) continue;
                    best = c;
                    bestD = d;
                }
            }
            return best;
        }

        private static GameObject interiorPlant;

        private static RemoteWorkerDock InteriorDock()
        {
            Clustercraft craft = Craft();
            if (craft == null) return null;
            int w = craft.ModuleInterface.GetInteriorWorld().id;
            return Components.RemoteWorkerDocks.GetItems(w).FirstOrDefault(d => d != null);
        }

        private static IEnumerator Remote(string[] p, StringBuilder o, Report r)
        {
            Clustercraft craft = Craft();
            if (!r.Require(craft != null, "a rocket (run 'rocket' first)")) yield break;
            WorldContainer interior = craft.ModuleInterface.GetInteriorWorld();
            switch (p[1])
            {
                case "setup":
                {
                    r.Check(Kit.Feature("RemoteWork").Active, "RemoteWork active");
                    o.Append("  interior bounds ").Append(interior.minimumBounds).Append(" - ").Append(interior.maximumBounds).Append('\n');
                    // The habitat starts as vacuum (it is filled from the rocket's tanks): breathable air for the plant.
                    for (int y = (int)interior.minimumBounds.y; y <= (int)interior.maximumBounds.y; y++)
                    {
                        for (int x = (int)interior.minimumBounds.x; x <= (int)interior.maximumBounds.x; x++)
                        {
                            int c = Grid.XYToCell(x, y);
                            if (Grid.IsValidCell(c) && Grid.WorldIdx[c] == interior.id && Grid.Element[c].id == SimHashes.Vacuum)
                                SimMessages.ReplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f);
                        }
                    }
                    ClusterManager.Instance.SetActiveWorld(interior.id);
                    yield return Kit.Frames(5);
                    // Inside the habitat: the dock (powered) and a planter with a ripe Mealwood.
                    // The habitat's room is the middle of the interior world: work from its door, on the room's floor.
                    ClustercraftInteriorDoor door = UnityEngine.Object.FindObjectsByType<ClustercraftInteriorDoor>(FindObjectsSortMode.None).FirstOrDefault(d => d != null && d.GetMyWorldId() == interior.id);
                    if (!r.Require(door != null, "the habitat's interior door")) yield break;
                    int doorCell = Grid.PosToCell(door);
                    BuildingDef dockDef = Assets.GetBuildingDef("RemoteWorkerDock");
                    BuildingDef planterDef = Assets.GetBuildingDef("PlanterBox");
                    bool Fits(BuildingDef d, int c) => d.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) && d.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _);
                    int dockCell = -1, planterCell = -1;
                    foreach (int dir in new[] { -1, 1 })
                    {
                        for (int dx = 2; dx <= 5 && dockCell < 0; dx++)
                        {
                            int c = Grid.OffsetCell(doorCell, dir * dx, 0), p2 = Grid.OffsetCell(c, dir, 0);
                            if (Fits(dockDef, c) && Fits(planterDef, p2)) { dockCell = c; planterCell = p2; }
                        }
                        if (dockCell >= 0) break;
                    }
                    o.Append("  door ").Append(Grid.CellToXY(doorCell)).Append(", dock ").Append(dockCell >= 0 ? Grid.CellToXY(dockCell).ToString() : "none").Append(", planter ").Append(planterCell >= 0 ? Grid.CellToXY(planterCell).ToString() : "none").Append('\n');
                    if (!r.Require(dockCell >= 0, "room for the dock and a planter in the habitat")) yield break;
                    GameObject dock = BuildAt("RemoteWorkerDock", dockCell, out string f1);
                    if (!r.Require(dock != null, "dock built in the interior", f1)) yield break;
                    yield return Kit.Frames(3);
                    CameraController.Instance.SnapTo(new Vector3(dock.transform.position.x, dock.transform.position.y, CameraController.Instance.transform.position.z), 8f);
                    yield return Kit.Frames(5);
                    yield return PowerAbove(dock, o);
                    GameObject planter = planterCell >= 0 ? BuildAt("PlanterBox", planterCell, out _) : null;
                    if (!r.Require(planter != null, "planter built in the interior next to the dock")) yield break;
                    // The dock's own needs (B14: steel for the robot, oil for upkeep).
                    Storage ds = dock.GetComponent<Storage>();
                    ds.Store(ElementLoader.FindElementByHash(SimHashes.Steel).substance.SpawnResource(dock.transform.position, 200f, 293f, byte.MaxValue, 0), true);
                    ds.Store(ElementLoader.FindElementByHash(SimHashes.CrudeOil).substance.SpawnResource(dock.transform.position, 40f, 293f, byte.MaxValue, 0), true);
                    // The controller on the start asteroid, on the Printing Pod's floor, powered.
                    ClusterManager.Instance.SetActiveWorld(0);
                    yield return Kit.Frames(5);
                    // The start room has no free floor: open a pocket on its left, at floor level, for the controller.
                    int pod = PodCell();
                    int wall = pod;
                    while (!Grid.Solid[wall] && Grid.CellToXY(pod).x - Grid.CellToXY(wall).x < 30) wall = Grid.CellLeft(wall);
                    bool pocketMade = Grid.Element[Grid.CellLeft(Grid.CellLeft(wall))].IsGas;   // an earlier run opened it already
                    Vector2I wxy = Grid.CellToXY(wall);
                    for (int x = wxy.x - 6; x <= wxy.x && !pocketMade; x++)
                        for (int y = wxy.y; y <= wxy.y + 2; y++)
                            SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f);
                    for (int x = wxy.x - 7; x <= wxy.x; x++)
                        if (!Grid.Solid[Grid.XYToCell(x, wxy.y - 1)]) SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, wxy.y - 1), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                    yield return RunUntil(() => false, 2f, new bool[1]);
                    int termCell = OpenFloorNear("RemoteWorkTerminal", pod, 20);
                    if (termCell < 0) termCell = OpenFloorNear("RemoteWorkTerminal", pod, 20, false);
                    BuildingDef td = Assets.GetBuildingDef("RemoteWorkTerminal");
                    o.Append("  controller ").Append(td.WidthInCells).Append("x").Append(td.HeightInCells).Append(" at ").Append(termCell >= 0 ? Grid.CellToXY(termCell).ToString() : "none").Append('\n');
                    GameObject term = termCell >= 0 ? BuildAt("RemoteWorkTerminal", termCell, out _) : null;
                    if (!r.Require(term != null, "controller built near the pod")) yield break;
                    yield return Kit.Frames(3);
                    CameraController.Instance.SnapTo(new Vector3(term.transform.position.x, term.transform.position.y, CameraController.Instance.transform.position.z), 8f);
                    yield return Kit.Frames(5);
                    yield return Power(term, o);
                    // The controller holds databanks (its converter needs some to count as supplied, B14 'banks').
                    GameObject bank = Spawn(DatabankHelper.ID, termCell, Grid.SceneLayer.Ore);
                    bank.GetComponent<PrimaryElement>().Units = 10f;
                    term.GetComponent<Storage>().Store(bank, true);
                    term.GetComponent<Prioritizable>()?.SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1));
                    yield return Kit.Frames(5);
                    PlantablePlot plot = planter.GetComponent<PlantablePlot>();
                    plot.ForceDeposit(Spawn("BasicSingleHarvestPlantSeed", planterCell, Grid.SceneLayer.Ore));
                    bool[] ok = new bool[1];
                    yield return RunUntil(() => plot.Occupant != null, 5f, ok);
                    interiorPlant = plot.Occupant;
                    if (!r.Require(interiorPlant != null, "a Mealwood in the planter")) yield break;
                    interiorPlant.GetComponent<Growing>().OverrideMaturityLevel(1f);
                    yield return RunUntil(() => false, 1f, new bool[1]);
                    Harvestable hv = interiorPlant.GetComponent<Harvestable>();
                    if (!hv.CanBeHarvested) hv.SetCanBeHarvested(true);
                    interiorPlant.GetComponent<HarvestDesignatable>().SetHarvestWhenReady(true);
                    interiorPlant.GetComponent<HarvestDesignatable>().MarkForHarvest();
                    // The controller's side screen lists the interior dock; pick it there.
                    Kit.Focus(term, 8f);
                    Kit.Select(term);
                    yield return Kit.Frames(10);
                    o.Append("  alive: dock ").Append(dock != null).Append(" planter ").Append(planter != null).Append(" controller ").Append(term != null)
                        .Append("; docks per world: ").Append(string.Join(", ", Components.RemoteWorkerDocks.GetWorldsIds().Select(w => w + "=" + Components.RemoteWorkerDocks.GetItems(w).Count).ToArray()))
                        .Append("; interior discovered ").Append(interior.IsDiscovered).Append('\n');
                    if (!r.Require(dock != null && term != null, "dock and controller still exist")) yield break;
                    RemoteWorkTerminalSidescreen side = Kit.SideScreen<RemoteWorkTerminalSidescreen>();
                    if (!r.Require(side != null, "controller side screen")) yield break;
                    var rows = new List<string>();
                    for (int i = 0; i < side.rowContainer.childCount; i++)
                    {
                        GameObject row = side.rowContainer.GetChild(i).gameObject;
                        if (row.activeSelf) rows.Add(string.Join(" ", Kit.Texts(row).ToArray()));
                    }
                    o.Append("  side screen rows: ").Append(string.Join(" || ", rows.ToArray())).Append('\n');
                    bool listed = rows.Any(x => x.Contains(interior.GetProperName()));
                    r.Check(listed, "the interior dock is listed on the controller (other world)");
                    bool off = RemoteWork.IsOffWorld(term, dock, out int hexes);
                    o.Append("  IsOffWorld ").Append(off).Append(" hexes ").Append(hexes).Append('\n');
                    r.Check(!off, "a landed rocket's interior counts as the same place (free)");
                    string row0 = rows.FirstOrDefault(x => x.Contains(interior.GetProperName())) ?? "";
                    r.Check(!off ? !row0.Contains("/cycle") || row0.Contains(": 0 ") : true, "the listed row shows no databank cost for a landed rocket", row0);
                    RemoteWorkTerminal t = term.GetComponent<RemoteWorkTerminal>();
                    t.FutureDock = dock.GetComponent<RemoteWorkerDock>();
                    term.GetComponent<RemoteWork.TerminalLink>()?.SetHomeByPlayer(dock.GetComponent<RemoteWorkerDock>());
                    Kit.Deselect();
                    yield return RunUntil(() => dock.GetComponent<RemoteWorkerDock>().RemoteWorker != null, 30f, ok);
                    o.Append("  dock operational ").Append(dock.GetComponent<Operational>().IsOperational).Append(", robot ").Append(ok[0]).Append(", controller operational ").Append(term.GetComponent<Operational>().IsOperational)
                        .Append(" flags dock: ").Append(Flags(dock)).Append(" / controller: ").Append(Flags(term)).Append('\n');
                    r.Check(ok[0], "the interior dock made its Remote Worker");
                    break;
                }
                case "watch":
                {
                    RemoteWorkerDock dock = InteriorDock();
                    if (!r.Require(dock != null, "the interior dock")) yield break;
                    GameObject plant = interiorPlant ?? Components.Uprootables.Items.Select(u => u == null ? null : u.gameObject).Concat(UnityEngine.Object.FindObjectsByType<Harvestable>(FindObjectsSortMode.None).Select(h => h.gameObject))
                        .FirstOrDefault(g => g != null && g.GetMyWorldId() == interior.id && g.HasTag(GameTags.Plant));
                    if (!r.Require(plant != null, "the plant in the interior")) yield break;
                    Harvestable hv = plant != null ? plant.GetComponent<Harvestable>() : null;
                    bool[] ok = new bool[1];
                    float t0 = Time.realtimeSinceStartup;
                    bool sawRemote = false;
                    WorkerBase robot = null;
                    yield return RunUntil(() =>
                    {
                        robot = dock.RemoteWorker != null ? dock.RemoteWorker.GetComponent<WorkerBase>() : null;
                        if (robot != null && robot.GetWorkable() is Harvestable) sawRemote = true;
                        return hv == null || !hv.CanBeHarvested;
                    }, float.Parse(p[2], Inv), ok, 2);
                    RemoteWorkTerminal tm = UnityEngine.Object.FindObjectsByType<RemoteWorkTerminal>(FindObjectsSortMode.None).FirstOrDefault(x => x != null && x.CurrentDock == dock);
                    o.Append("  after ").Append((Time.realtimeSinceStartup - t0).ToString("F0", Inv)).Append(" s: harvested ").Append(ok[0]).Append(", the Remote Worker was seen harvesting ").Append(sawRemote)
                        .Append("; dock flags off: ").Append(Flags(dock.gameObject)).Append("; controller ").Append(tm != null ? Flags(tm.gameObject) + " worker " + (tm.worker != null ? tm.worker.GetProperName() : "-") : "none linked").Append('\n');
                    r.Check(ok[0] && sawRemote, "the Remote Worker harvested the plant in the rocket interior");
                    break;
                }
                default: r.Check(false, "known remote step"); break;
            }
        }

        private static string Flags(GameObject go)
        {
            Operational op = go.GetComponent<Operational>();
            if (op == null) return "-";
            return string.Join(",", op.Flags.Where(kv => !kv.Value).Select(kv => kv.Key.Name).ToArray());
        }

        // ================================================================== Geothermal story trait, Ceres replaced

        /// <summary>
        /// geo:setup (main menu): New colony on a cluster that has the Geothermal Heat Pump (Ceres), then its start asteroid
        /// replaced by another start world; reports the validation band. With the option off the window must warn that the
        /// victory is lost ("GeothermalImperative"); with it on, it must not (the trait adds the heat pump).
        /// geo:start presses Start; then ColonyGenTest "wait" and "embark:<name>"; geo:check (in the colony) counts heat pumps.
        /// </summary>
        private static IEnumerator Geo(string[] p, StringBuilder o, Report r)
        {
            var S = GravitasToolkit.Features.NewColony.NewColonyFeature.Service;
            bool traitOn = Kit.Feature("ClusterSetup").Active; // the Geothermal Heat Pump trait is part of New colony
            switch (p[1])
            {
                case "setup":
                {
                    if (!r.Require(S != null && MainMenu.Instance != null, "New colony at the main menu")) yield break;
                    o.Append("  New colony (Geothermal trait) active: ").Append(traitOn).Append(", Spaced Out: ").Append(DlcManager.FeatureClusterSpaceEnabled()).Append('\n');
                    GravitasToolkit.Features.NewColony.Ui.NcWindow.Current?.Close();
                    yield return Kit.Frames(2);
                    GravitasToolkit.Features.NewColony.NewColonyFeature.Window.Open(S, S.CreateFromCurrentSettings());
                    yield return Kit.Frames(10);
                    var win = GravitasToolkit.Features.NewColony.Ui.NcWindow.Current;
                    if (!r.Require(win != null, "window open")) yield break;
                    int wantCategory = DlcManager.FeatureClusterSpaceEnabled() ? 2 : 0;
                    var ceres = S.Clusters().FirstOrDefault(c => c.Tags.Contains("GeothermalImperative") && c.Category == wantCategory)
                        ?? S.Clusters().FirstOrDefault(c => c.Tags.Contains("GeothermalImperative"));
                    o.Append("  clusters with the heat pump: ").Append(string.Join(", ", S.Clusters().Where(c => c.Tags.Contains("GeothermalImperative")).Select(c => c.Id + "/" + c.Category).ToArray())).Append('\n');
                    if (!r.Require(ceres != null, "a Ceres cluster")) yield break;
                    win.OpenAsteroid(win.Setup.StartIndex);
                    win.Cards.OpenPicker("pick");
                    win.Cards.PickCluster(ceres.Id);
                    win.Modal.Buttons[GravitasToolkit.Features.NewColony.Ui.NcText.Ok].Press();
                    yield return Kit.Frames(10);
                    r.Equal(ceres.Id, win.Setup.ClusterId, "Ceres cluster chosen");
                    List<GravitasToolkit.Features.NewColony.SetupProblem> before = S.Validate(win.Setup);
                    o.Append("  with Ceres: ").Append(string.Join(" | ", before.Select(x => x.ToString()).ToArray())).Append('\n');
                    r.Check(!before.Exists(x => x.Code == "GeothermalImperative"), "with Ceres: no heat pump warning");
                    int si = win.Setup.StartIndex;
                    string oldWorld = win.Setup.Asteroids[si].World;
                    win.OpenAsteroid(si);
                    win.Cards.OpenPicker("pick");
                    win.Cards.SetSearch("");
                    yield return Kit.Frames(3);
                    var choice = (win.Cards.Choices ?? new List<GravitasToolkit.Features.NewColony.WorldChoice>()).FirstOrDefault(ch => ch.Unavailable == null && ch.World.CanStart && ch.World.Path.IndexOf("Ceres", StringComparison.OrdinalIgnoreCase) < 0);
                    var all = S.WorldChoices(win.Cards.Draft ?? win.Setup, si);
                    o.Append("  choices in picker ").Append(win.Cards.Choices?.Count ?? -1).Append(", from the service ").Append(all.Count).Append(": ")
                        .Append(string.Join(", ", all.Take(12).Select(ch => ch.World.Path + (ch.World.CanStart ? "*" : "") + (ch.Unavailable != null ? "(x)" : "")).ToArray())).Append('\n');
                    if (choice == null) choice = all.FirstOrDefault(ch => ch.Unavailable == null && ch.World.CanStart && ch.World.Path.IndexOf("Ceres", StringComparison.OrdinalIgnoreCase) < 0);
                    if (!r.Require(choice != null, "another start world")) yield break;
                    win.Cards.PickWorld(choice.World.Path);
                    win.Modal.Buttons[GravitasToolkit.Features.NewColony.Ui.NcText.Ok].Press();
                    yield return Kit.Frames(10);
                    o.Append("  start asteroid ").Append(oldWorld).Append(" -> ").Append(win.Setup.Asteroids[win.Setup.StartIndex].World).Append('\n');
                    r.Check(win.Setup.Asteroids[win.Setup.StartIndex].World != oldWorld, "Ceres replaced as the start asteroid");
                    List<GravitasToolkit.Features.NewColony.SetupProblem> after = S.Validate(win.Setup);
                    o.Append("  Ceres replaced: ").Append(string.Join(" | ", after.Select(x => x.ToString()).ToArray())).Append("\n  band: ").Append(win.BandText).Append('\n');
                    bool warned = after.Exists(x => x.Code == "GeothermalImperative");
                    if (traitOn) r.Check(!warned, "option on: no 'victory lost' warning (the story trait adds the heat pump)");
                    else r.Check(warned, "option off: the window warns that the heat pump victory is lost");
                    r.Check(!after.Exists(x => x.Severity == GravitasToolkit.Features.NewColony.ProblemSeverity.Error), "no error: Start allowed");
                    break;
                }
                case "start":
                {
                    var win = GravitasToolkit.Features.NewColony.Ui.NcWindow.Current;
                    if (!r.Require(win != null && !win.StartButton.Disabled, "Start enabled")) yield break;
                    win.StartButton.Press();
                    yield return Kit.Frames(5);
                    break;
                }
                case "check":
                {
                    if (!r.Require(Game.Instance != null, "in the new colony")) yield break;
                    // World generation objects spawn when their cells are revealed: count the spawned and the pending ones.
                    int pumps = 0, vents = 0;
                    foreach (KPrefabID k in UnityEngine.Object.FindObjectsByType<KPrefabID>(FindObjectsSortMode.None))
                    {
                        if (k != null && k.PrefabTag.Name == "GeothermalControllerEntity") pumps++;
                        if (k != null && k.PrefabTag.Name == "GeothermalVentEntity") vents++;
                    }
                    var spawner = UnityEngine.Object.FindAnyObjectByType<WorldGenSpawner>();
                    var pending = HarmonyLib.Traverse.Create(spawner).Field("spawnInfos").GetValue() as TemplateClasses.Prefab[];
                    if (pending != null)
                    {
                        pumps += pending.Count(x => x.id == "GeothermalControllerEntity");
                        vents += pending.Count(x => x.id == "GeothermalVentEntity");
                    }
                    string stories = string.Join(", ", ClusterManager.Instance.WorldContainers.SelectMany(w => w.StoryTraitIds ?? new List<string>()).Distinct().ToArray());
                    o.Append("  worlds ").Append(ClusterManager.Instance.WorldContainers.Count()).Append(", heat pumps ").Append(pumps).Append(", vents ").Append(vents).Append(", story traits: ").Append(stories).Append('\n');
                    if (traitOn) r.Check(pumps > 0 && vents > 0 && stories.Contains("GravitasToolkit_Geothermal"), "option on: the story trait placed a heat pump and its vents");
                    else r.Check(pumps == 0 && !stories.Contains("GravitasToolkit_Geothermal"), "option off: no heat pump, no mod story trait");
                    r.Check(Components.LiveMinionIdentities.Count > 0, "the colony runs (Duplicants alive)");
                    break;
                }
                default: r.Check(false, "known geo step"); break;
            }
        }

        // ================================================================== booster to a Flydo

        private static RobotBoosterSlot flydoSlot;

        private static IEnumerator Flydo(string[] p, StringBuilder o, Report r)
        {
            switch (p[1])
            {
                case "setup":
                {
                    if (!r.Require(RobotBoosters.IsActive && RobotBoosters.ContentAvailable, "RobotBoosters active with Bionic content")) yield break;
                    int pod = PodCell();
                    int cell = OpenFloorNear("Ladder", pod, 14);
                    GameObject flydo = Spawn("FetchDrone", cell);
                    yield return Kit.Frames(10);
                    flydoSlot = flydo.GetComponent<RobotBoosterSlot>();
                    if (!r.Require(flydoSlot != null && flydoSlot.Offered, "the Flydo has a booster slot")) yield break;
                    GameObject booster = Spawn("Booster_Carry1", Grid.OffsetCell(cell, 2, 0), Grid.SceneLayer.Ore);
                    yield return Kit.Frames(3);
                    flydoSlot.Choose(new Tag("Booster_Carry1"));
                    yield return Kit.Frames(5);
                    o.Append("  Flydo at ").Append(Grid.CellToXY(cell)).Append(", requesting ").Append(flydoSlot.Requesting).Append('\n');
                    r.Check(flydoSlot.Requesting, "a delivery is requested");
                    break;
                }
                case "watch":
                {
                    RobotBoosterSlot slot = flydoSlot ?? RobotBoosters.Live.FirstOrDefault(s => s != null && s.gameObject.PrefabID().Name == "FetchDrone" && s.Requesting);
                    if (!r.Require(slot != null, "the Flydo's slot")) yield break;
                    var carriers = new HashSet<string>();
                    bool[] ok = new bool[1];
                    float t0 = Time.realtimeSinceStartup;
                    yield return RunUntil(() =>
                    {
                        Chore ch = slot.fetchChore;
                        GameObject who = ch is FetchChore fc ? fc.fetcher : (ch != null && ch.driver != null ? ch.driver.gameObject : null);
                        if (who != null) carriers.Add(who.GetProperName() + (who == slot.gameObject ? " (itself)" : ""));
                        return slot.Installed != null;
                    }, float.Parse(p[2], Inv), ok);
                    o.Append("  after ").Append((Time.realtimeSinceStartup - t0).ToString("F0", Inv)).Append(" s: installed ").Append(slot.Installed != null ? slot.Installed.PrefabID().Name : "none")
                        .Append(", carried by ").Append(carriers.Count == 0 ? "?" : string.Join(", ", carriers.ToArray())).Append('\n');
                    r.Check(ok[0], "the booster was delivered and installed");
                    r.Check(!carriers.Any(c => c.EndsWith("(itself)")), "the Flydo did not fetch its own booster");
                    break;
                }
                default: r.Check(false, "known flydo step"); break;
            }
        }
    }
}
