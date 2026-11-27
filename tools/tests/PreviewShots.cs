// Option preview pictures (src/GravitasToolkit/previews/<FeatureId>.png, 480x270): builds a small scene per feature in the
// loaded colony, frames it and writes the picture. Run in the background on B5_E1_SO.sav (Spaced Out, all DLCs):
//   .\probe.ps1 test tests\PreviewShots.cs ToolkitTests.PreviewShots.Run "<ids>" -Background -TimeoutSec 320
// arg: ','-separated feature ids (scene names below), or "list". Pictures go to <ToolkitProbe state folder>\previews
// (tools\.runhome\probe\previews in background mode); copy the good ones to src\GravitasToolkit\previews and shrink them
// with tools\previews.py. Each scene carves its own stage (open air, granite floor and walls) on a grid of stages away
// from the start base, so scenes do not see each other. The colony is never saved.
// Some scenes need options that are off by default and restart-required (NoManualDelivery): set them in the run home's
// config.json before the launch.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Core;
using UnityEngine;

namespace ToolkitTests
{
    public static class PreviewShots
    {
        private const int OutW = 480, OutH = 270;
        private const int StageW = 28, StageH = 14;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly int[] StageRows = { 262, 280, 298, 316, 334, 200, 182, 164, 146, 128 };
        private static readonly HashSet<int> carved = new HashSet<int>();
        private static bool revealed;

        public static string OutDir => Path.Combine(Kit.StateDir, "previews");

        private delegate IEnumerator SceneFn(Ctx c);

        private static readonly Dictionary<string, SceneFn> Scenes = new Dictionary<string, SceneFn>
        {
            { "ZoomOut", ZoomOut },
            { "SensorLimits", SensorLimits },
            { "GeyserCalculator", GeyserCalculator },
            { "FilterableCompost", FilterableCompost },
            { "BottlerAutoDrop", BottlerAutoDrop },
            { "StorageCapacity", StorageCapacity },
            { "PipedSuperComputer", PipedSuperComputer },
            { "PipedSodaFountain", PipedSodaFountain },
            { "SweepyDockPorts", SweepyDockPorts },
            { "SuitTrashOutput", SuitTrashOutput },
            { "BetterAirFilters", BetterAirFilters },
            { "TubeCrossings", TubeCrossings },
            { "DrywallHidesPipes", DrywallHidesPipes },
            { "BuildableBackwall", BuildableBackwall },
            { "LogicLabels", LogicLabels },
            { "BuildingRanges", BuildingRanges },
            { "MiniPodDeconstruct", MiniPodDeconstruct },
            { "SandboxTools", SandboxTools },
            { "SweepByType", SweepByType },
            { "DebrisCard", DebrisCard },
            { "MuteAlerts", MuteAlerts },
            { "PipPlantOverlay", PipPlantOverlay },
            { "AutoSuitDelivery", AutoSuitDelivery },
            { "RobotBoosters", RobotBoosters },
            { "MaterialFinder", MaterialFinder },
            { "CritterInventory", CritterInventory },
            { "SpacePoiInfo", SpacePoiInfo },
            { "PlanWithoutMaterials", PlanWithoutMaterials },
            { "MaterialProperties", MaterialProperties },
            { "SkillQueue", SkillQueue },
            { "DupeGeneration", DupeGeneration },
            { "BionicStressReactions", BionicStressReactions },
            { "Blueprints", Blueprints },
            { "PerfMonitor", PerfMonitor },
            { "BatchStyles", BatchStyles },
            { "RoverRecharge", RoverRecharge },
            { "SandboxUnlock", SandboxUnlock },
            { "NoManualDelivery", NoManualDelivery },
            { "ClusterSetup", ClusterSetup },
            { "GeothermalStoryTrait", GeothermalStoryTrait },
            { "GermOverlayFilter", GermOverlayFilter },
            { "GermSensorFilter", GermSensorFilter },
        };

        /// <summary>One scene's state: its stage, what to frame, and the report.</summary>
        private sealed class Ctx
        {
            public string Id;
            public int Stage;
            public int X0, Y0;          // stage interior origin (bottom-left cell)
            public Report R;
            public StringBuilder O;
            public Rect? Frame;          // screen rect, top-left origin
            public int MinWidth = 900;   // crop at least this wide (screen px), so pictures are not blown up
            public bool Skip;
            public bool AnchorRight;     // crop flush with the frame's right edge (a side screen), not centred
            public bool AnchorBottom;    // crop flush with the frame's bottom edge (keeps the tool bar out)
            public float Pad = 24f;
            public readonly List<System.Action> Undo = new List<System.Action>();

            public int Cell(int dx, int dy) => Grid.XYToCell(X0 + dx, Y0 + dy);

            public void Add(Rect r) => Frame = Frame.HasValue ? Union(Frame.Value, r) : r;
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("PreviewShots " + arg, output);
            if (arg == "list")
            {
                output.Append(string.Join(",", Scenes.Keys.ToArray())).Append('\n');
                r.Summary();
                yield break;
            }
            Directory.CreateDirectory(OutDir);
            bool inColony = Game.Instance != null && SaveGame.Instance != null;
            if (inColony) Kit.Pause();
            if (!revealed && inColony)
            {
                Prepare();
                RevealWorld();
                revealed = true;
                yield return Kit.Frames(10);
            }
            string[] ids = arg == "all" ? Scenes.Keys.ToArray() : arg.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in ids)
            {
                string id = raw.Trim();
                if (!Scenes.TryGetValue(id, out SceneFn scene))
                {
                    r.Check(false, "known scene " + id);
                    continue;
                }
                int index = Array.IndexOf(Scenes.Keys.ToArray(), id);
                Ctx c = new Ctx { Id = id, Stage = index, R = r, O = output };
                StageOrigin(index, out c.X0, out c.Y0);
                output.Append("> ").Append(id).Append(" stage ").Append(c.X0).Append(',').Append(c.Y0).Append('\n');
                if (MainMenuScenes.Contains(id) != !inColony)
                {
                    r.Check(false, id + ": " + (inColony ? "taken at the main menu (start -MainMenu)" : "taken in a colony"));
                    continue;
                }
                if (id != "NoManualDelivery" && Options.Instance.NoManualDelivery)
                {
                    // On for its own picture only (it needs a restart to turn on); off at once for the others.
                    SetOption(c, "NoManualDelivery", false);
                }
                IEnumerator e = scene(c);
                yield return e;
                if (!c.Skip && r.Check(c.Frame.HasValue, id + ": something to frame"))
                {
                    yield return Kit.Frames(6);
                    yield return Capture(c);
                }
                foreach (System.Action undo in c.Undo)
                {
                    try { undo(); } catch (Exception ex) { output.Append("  undo failed: ").Append(ex.Message).Append('\n'); }
                }
                Reset();
                yield return Kit.Frames(3);
            }
            r.Summary();
        }

        // ================================================================== stages, camera, framing

        private static void StageOrigin(int i, out int x0, out int y0)
        {
            x0 = 6 + (i % 6) * 38;
            y0 = StageRows[(i / 6) % StageRows.Length];
        }

        /// <summary>A young colony knows almost nothing: research everything and discover common materials, so build menus have choices.</summary>
        private static void Prepare()
        {
            foreach (Tech tech in Db.Get().Techs.resources)
            {
                TechInstance ti = Research.Instance.Get(tech);
                if (ti != null && !ti.IsComplete()) ti.Purchased();
            }
            foreach (SimHashes el in new[] { SimHashes.Granite, SimHashes.SandStone, SimHashes.IgneousRock, SimHashes.SedimentaryRock, SimHashes.Obsidian,
                SimHashes.Cuprite, SimHashes.IronOre, SimHashes.GoldAmalgam, SimHashes.Copper, SimHashes.Iron, SimHashes.Steel, SimHashes.Polypropylene,
                SimHashes.Sand, SimHashes.Dirt, SimHashes.Algae, SimHashes.Water, SimHashes.Oxygen, SimHashes.Ice, SimHashes.Glass })
            {
                DiscoveredResources.Instance.Discover(el.CreateTag());
            }
        }

        private static void RevealWorld()
        {
            WorldContainer w = ClusterManager.Instance.GetWorld(0);
            for (int y = (int)w.minimumBounds.y; y <= (int)w.maximumBounds.y; y++)
            {
                for (int x = (int)w.minimumBounds.x; x <= (int)w.maximumBounds.x; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(cell))
                    {
                        Grid.Reveal(cell, byte.MaxValue, true);
                    }
                }
            }
        }

        /// <summary>
        /// Carves the scene's stage: open air (oxygen, 20 C), granite floor, walls and roof; removes what an earlier run
        /// of the scene built there and the loose items, critters and plants the carving left.
        /// </summary>
        private static IEnumerator Carve(Ctx c, int w = StageW, int h = StageH)
        {
            ClearStage(c.X0 - 1, c.Y0 - 1, c.X0 + StageW, c.Y0 + StageH);
            yield return Kit.Frames(3);
            carved.Add(c.Stage);
            for (int x = c.X0 - 1; x <= c.X0 + w; x++)
            {
                for (int y = c.Y0 - 1; y <= c.Y0 + h; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell))
                    {
                        continue;
                    }
                    bool inside = x >= c.X0 && x < c.X0 + w && y >= c.Y0 && y < c.Y0 + h;
                    if (inside)
                    {
                        SimMessages.ReplaceAndDisplaceElement(cell, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f);
                    }
                    else
                    {
                        SimMessages.ReplaceAndDisplaceElement(cell, SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                    }
                }
            }
            yield return Kit.Frames(10);
            ClearStage(c.X0 - 1, c.Y0 - 1, c.X0 + StageW, c.Y0 + StageH, buildings: false);
            yield return Kit.Frames(2);
        }

        private static bool In(GameObject go, int x0, int y0, int x1, int y1)
        {
            if (go == null) return false;
            Vector2I xy = Grid.CellToXY(Grid.PosToCell(go));
            return xy.x >= x0 && xy.x <= x1 && xy.y >= y0 && xy.y <= y1 && go.GetMyWorldId() == 0;
        }

        private static void ClearStage(int x0, int y0, int x1, int y1, bool buildings = true)
        {
            var doomed = new List<GameObject>();
            foreach (Pickupable p in Components.Pickupables.Items)
            {
                if (p != null && !p.HasTag(GameTags.BaseMinion) && In(p.gameObject, x0, y0, x1, y1)) doomed.Add(p.gameObject);
            }
            foreach (Brain b in Components.Brains.Items)
            {
                if (b != null && !b.HasTag(GameTags.BaseMinion) && In(b.gameObject, x0, y0, x1, y1)) doomed.Add(b.gameObject);
            }
            foreach (KPrefabID k in UnityEngine.Object.FindObjectsByType<KPrefabID>(FindObjectsSortMode.None))
            {
                if (k != null && (k.HasTag(GameTags.Plant) || k.HasTag(GameTags.PlantBranch) || k.GetComponent<Uprootable>() != null)
                    && In(k.gameObject, x0, y0, x1, y1)) doomed.Add(k.gameObject);
            }
            if (buildings)
            {
                // Props and set pieces the world generation left there (they are not buildings).
                foreach (KSelectable s in UnityEngine.Object.FindObjectsByType<KSelectable>(FindObjectsSortMode.None))
                {
                    if (s != null && s.GetComponent<KPrefabID>() != null && !s.HasTag(GameTags.BaseMinion) && s.GetComponent<Building>() == null && s.GetComponent<WorldContainer>() == null
                        && s.GetComponent<OccupyArea>() != null && In(s.gameObject, x0, y0, x1, y1)) doomed.Add(s.gameObject);
                }
                foreach (BuildingComplete b in Components.BuildingCompletes.Items)
                {
                    if (b != null && In(b.gameObject, x0, y0, x1, y1)) doomed.Add(b.gameObject);
                }
                foreach (Constructable k in UnityEngine.Object.FindObjectsByType<Constructable>(FindObjectsSortMode.None))
                {
                    if (k != null && In(k.gameObject, x0, y0, x1, y1)) doomed.Add(k.gameObject);
                }
            }
            foreach (GameObject go in doomed.Distinct())
            {
                Util.KDestroyGameObject(go);
            }
        }

        /// <summary>Hides the screen-space interface (not world-space labels and icons) until the scene ends.</summary>
        private static void HideHud(Ctx c)
        {
            CanvasGroup[] groups =
            {
                GameScreenManager.Instance.ssOverlayCanvas.GetComponent<CanvasGroup>(),
                GameScreenManager.Instance.ssHoverTextCanvas.GetComponent<CanvasGroup>(),
            };
            foreach (CanvasGroup g in groups)
            {
                float old = g.alpha;
                g.alpha = 0f;
                c.Undo.Add(() => g.alpha = old);
            }
        }

        /// <summary>Camera centred on a world point; zoom = orthographic size (half the view height in cells).</summary>
        private static IEnumerator Cam(Vector3 centre, float zoom)
        {
            CameraController cc = CameraController.Instance;
            cc.SnapTo(new Vector3(centre.x, centre.y, cc.transform.position.z), zoom);
            yield return Kit.Frames(4);
        }

        private static Vector3 CellPos(int cell) => Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);

        private static Vector3 Mid(Ctx c, float dx, float dy) => new Vector3(c.X0 + dx, c.Y0 + dy, 0f);

        /// <summary>Screen rect (top-left origin) of a world rectangle given in cells (inclusive).</summary>
        private static Rect WorldRect(float x0, float y0, float x1, float y1)
        {
            Vector3 a = Camera.main.WorldToScreenPoint(new Vector3(x0, y0, 0f));
            Vector3 b = Camera.main.WorldToScreenPoint(new Vector3(x1 + 1f, y1 + 1f, 0f));
            float left = Mathf.Min(a.x, b.x), right = Mathf.Max(a.x, b.x);
            float bottom = Mathf.Min(a.y, b.y), top = Mathf.Max(a.y, b.y);
            return new Rect(left, Screen.height - top, right - left, top - bottom);
        }

        private static Rect CellsRect(Ctx c, int dx0, int dy0, int dx1, int dy1) => WorldRect(c.X0 + dx0, c.Y0 + dy0, c.X0 + dx1, c.Y0 + dy1);

        /// <summary>Screen rect of a building (its cells), top-left origin.</summary>
        private static Rect BuildingRect(GameObject go)
        {
            Building b = go.GetComponent<Building>();
            if (b == null)
            {
                Vector3 p = go.transform.position;
                return WorldRect(p.x - 0.5f, p.y, p.x - 0.5f, p.y);
            }
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (int cell in b.PlacementCells)
            {
                Vector2I xy = Grid.CellToXY(cell);
                minX = Math.Min(minX, xy.x); minY = Math.Min(minY, xy.y);
                maxX = Math.Max(maxX, xy.x); maxY = Math.Max(maxY, xy.y);
            }
            return WorldRect(minX, minY, maxX, maxY);
        }

        /// <summary>Screen rect of a UI element, top-left origin.</summary>
        private static Rect UiRect(Transform t)
        {
            RectTransform rt = t as RectTransform;
            if (rt == null)
            {
                return new Rect();
            }
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            float l = float.MaxValue, rr = float.MinValue, b = float.MaxValue, tp = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector2 s = RectTransformUtility.WorldToScreenPoint(cam, corner);
                l = Mathf.Min(l, s.x); rr = Mathf.Max(rr, s.x);
                b = Mathf.Min(b, s.y); tp = Mathf.Max(tp, s.y);
            }
            return new Rect(l, Screen.height - tp, rr - l, tp - b);
        }

        private static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private static string R(Rect r) => string.Format(Inv, "{0:F0},{1:F0} {2:F0}x{3:F0}", r.x, r.y, r.width, r.height);

        /// <summary>Shown side screens (one rect around them all), else null.</summary>
        private static Rect? SideScreenRect()
        {
            DetailsScreen ds = DetailsScreen.Instance;
            if (ds == null || ds.sideScreen == null || !ds.sideScreen.activeInHierarchy)
            {
                return null;
            }
            return UiRect(ds.sideScreen.transform);
        }

        private static Rect? DetailsRect()
        {
            DetailsScreen ds = DetailsScreen.Instance;
            if (ds == null || !ds.gameObject.activeInHierarchy)
            {
                return null;
            }
            return UiRect(ds.transform);
        }

        /// <summary>
        /// Moves the camera so that a world point lands on a screen x (top-left px), keeping zoom and height.
        /// Used to put a building just left of the side screen.
        /// </summary>
        private static IEnumerator PutAtScreenX(Vector3 world, float screenX, float screenY)
        {
            Vector3 s = Camera.main.WorldToScreenPoint(world);
            float unitsPerPx = 2f * Camera.main.orthographicSize / Screen.height;
            Vector3 cam = CameraController.Instance.transform.position;
            float dx = (s.x - screenX) * unitsPerPx;
            float dy = ((Screen.height - s.y) - screenY) * unitsPerPx;
            yield return Cam(new Vector3(cam.x + dx, cam.y - dy, 0f), Camera.main.orthographicSize);
        }

        // ================================================================== capture

        private static IEnumerator Capture(Ctx c)
        {
            Rect f = c.Frame.Value;
            float pad = c.Pad;
            f = Rect.MinMaxRect(f.xMin - pad, f.yMin - pad, f.xMax + pad, f.yMax + pad);
            float w = Mathf.Max(f.width, c.MinWidth, f.height * 16f / 9f, OutW);
            w = Mathf.Min(w, Screen.width);
            float h = w * 9f / 16f;
            if (h > Screen.height)
            {
                h = Screen.height;
                w = h * 16f / 9f;
            }
            int iw = Mathf.RoundToInt(w / 16f) * 16, ih = iw / 16 * 9;
            float cx = f.center.x, cy = f.center.y;
            int x = Mathf.Clamp(Mathf.RoundToInt(c.AnchorRight ? f.xMax - pad + 4f - iw : cx - iw / 2f), 0, Screen.width - iw);
            int y = Mathf.Clamp(Mathf.RoundToInt(c.AnchorBottom ? f.yMax - pad + 6f - ih : cy - ih / 2f), 0, Screen.height - ih);
            string path = Path.Combine(OutDir, c.Id + ".png");
            ToolkitProbe.Req req = new ToolkitProbe.Req();
            req.Q["path"] = path;
            req.Q["x"] = x.ToString(Inv);
            req.Q["y"] = y.ToString(Inv);
            req.Q["w"] = iw.ToString(Inv);
            req.Q["h"] = ih.ToString(Inv);
            req.Q["maxw"] = OutW.ToString(Inv);
            yield return ToolkitProbe.Shots.Take(req);
            string reply = req.response ?? "";
            c.O.Append("  frame ").Append(R(c.Frame.Value)).Append(" crop ").Append(x).Append(',').Append(y).Append(' ').Append(iw).Append('x').Append(ih).Append('\n');
            c.R.Check(reply.StartsWith("ok"), c.Id + ": picture written", reply.Split('\n')[0]);
        }

        private static void Reset()
        {
            try
            {
                Kit.Deselect();
                if (OverlayScreen.Instance != null && OverlayScreen.Instance.mode != OverlayModes.None.ID)
                {
                    OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
                }
                if (PlayerController.Instance != null && SelectTool.Instance != null && PlayerController.Instance.ActiveTool != SelectTool.Instance)
                {
                    SelectTool.Instance.Activate();
                }
            }
            catch (Exception)
            {
            }
        }

        // ================================================================== building helpers

        private static GameObject Build(Ctx c, string defId, int dx, int dy, Orientation o = Orientation.Neutral, Tag[] mats = null)
        {
            BuildingDef def = Assets.GetBuildingDef(defId);
            int cell = c.Cell(dx, dy);
            if (def == null)
            {
                c.R.Check(false, c.Id + ": def " + defId);
                return null;
            }
            if (!def.IsValidPlaceLocation(null, cell, o, out string fail))
            {
                c.R.Check(false, c.Id + ": " + defId + " placeable at " + dx + "," + dy, fail);
                return null;
            }
            // The first "plastic" is Visco-Gel, solid only below -30 C: a building made of it would melt.
            mats = mats ?? def.DefaultElements().Select(t => t == SimHashes.SolidViscoGel.CreateTag() ? SimHashes.Polypropylene.CreateTag() : t).ToArray();
            GameObject go = def.Build(cell, o, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            return go;
        }

        private static GameObject SpawnPrefab(string id, int cell, Grid.SceneLayer layer = Grid.SceneLayer.Creatures)
        {
            GameObject prefab = Assets.GetPrefab(new Tag(id));
            if (prefab == null)
            {
                return null;
            }
            GameObject go = GameUtil.KInstantiate(prefab, Grid.CellToPosCBC(cell, layer), layer);
            go.SetActive(true);
            return go;
        }

        private static List<int> Row(Ctx c, int dx0, int dx1, int dy)
        {
            var cells = new List<int>();
            int step = dx1 >= dx0 ? 1 : -1;
            for (int x = dx0; x != dx1 + step; x += step)
            {
                cells.Add(c.Cell(x, dy));
            }
            return cells;
        }

        private static List<int> Col(Ctx c, int dx, int dy0, int dy1)
        {
            var cells = new List<int>();
            int step = dy1 >= dy0 ? 1 : -1;
            for (int y = dy0; y != dy1 + step; y += step)
            {
                cells.Add(c.Cell(dx, y));
            }
            return cells;
        }

        private static IEnumerator Overlay(HashedString mode)
        {
            OverlayScreen.Instance.ToggleOverlay(mode);
            yield return Kit.Frames(8);
        }

        private static IEnumerator SelectAndWait(GameObject go)
        {
            Kit.Select(go);
            yield return Kit.Frames(8);
        }

        private static void SetOption(Ctx c, string name, object value)
        {
            PropertyInfo p = typeof(Options).GetProperty(name);
            object old = p.GetValue(Options.Instance);
            p.SetValue(Options.Instance, value);
            ApplyOptions();
            c.Undo.Add(() => { p.SetValue(Options.Instance, old); ApplyOptions(); });
        }

        private static void ApplyOptions() => FeatureRegistry.ApplyOptions();

        /// <summary>Port cell of a building's secondary conduit input/output (the mod's extra ports), or -1.</summary>
        private static int SecondaryPortCell(GameObject go, ConduitType type, bool output)
        {
            Building b = go.GetComponent<Building>();
            foreach (Component comp in go.GetComponents<Component>())
            {
                if (!output && comp is ISecondaryInput si && si.HasSecondaryConduitType(type))
                {
                    return Grid.OffsetCell(b.GetCell(), b.GetRotatedOffset(si.GetSecondaryConduitOffset(type)));
                }
                if (output && comp is ISecondaryOutput so && so.HasSecondaryConduitType(type))
                {
                    return Grid.OffsetCell(b.GetCell(), b.GetRotatedOffset(so.GetSecondaryConduitOffset(type)));
                }
            }
            return -1;
        }

        /// <summary>A straight run of conduit from a port cell outwards: horizontal by dx cells then vertical by dy.</summary>
        private static IEnumerator PipeFrom(string defId, int portCell, int dx, int dy)
        {
            var cells = new List<int> { portCell };
            Vector2I p = Grid.CellToXY(portCell);
            int x = p.x, y = p.y;
            for (int i = 0; i < Math.Abs(dx); i++) { x += Math.Sign(dx); cells.Add(Grid.XYToCell(x, y)); }
            for (int i = 0; i < Math.Abs(dy); i++) { y += Math.Sign(dy); cells.Add(Grid.XYToCell(x, y)); }
            yield return Kit.DragUtility(defId, cells);
        }

        /// <summary>Port cell of a building's conduit input/output of that type: the mod's extra port first, else the def's own.</summary>
        private static int PortCell(GameObject go, ConduitType type, bool output)
        {
            int cell = SecondaryPortCell(go, type, output);
            if (cell >= 0)
            {
                return cell;
            }
            Building b = go.GetComponent<Building>();
            if (!output && b.Def.InputConduitType == type) return b.GetUtilityInputCell();
            if (output && b.Def.OutputConduitType == type) return b.GetUtilityOutputCell();
            return -1;
        }

        private static Rect CellRect(int cell)
        {
            Vector2I xy = Grid.CellToXY(cell);
            return WorldRect(xy.x, xy.y, xy.x, xy.y);
        }

        /// <summary>Rects of the visible texts under root that match.</summary>
        private static List<Rect> TextRects(GameObject root, Func<string, bool> match)
        {
            var list = new List<Rect>();
            if (root == null) return list;
            foreach (TMPro.TMP_Text t in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
            {
                if (t.isActiveAndEnabled && match(ToolkitProbe.Ui.StripTags(t.text)))
                {
                    list.Add(UiRect(t.transform));
                }
            }
            return list;
        }

        /// <summary>The rect of a button whose label contains the text (the label's clickable parent), or null.</summary>
        private static Rect? ButtonRect(GameObject root, string label)
        {
            if (root == null) return null;
            foreach (TMPro.TMP_Text t in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
            {
                if (t.isActiveAndEnabled && ToolkitProbe.Ui.StripTags(t.text).IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Transform b = t.transform;
                    KButton kb = t.GetComponentInParent<KButton>();
                    if (kb != null) b = kb.transform;
                    return UiRect(b);
                }
            }
            return null;
        }

        private static void HideSideScreen(Ctx c)
        {
            DetailsScreen ds = DetailsScreen.Instance;
            if (ds.sideScreen != null && ds.sideScreen.activeSelf)
            {
                ds.sideScreen.SetActive(false);
                c.Undo.Add(() => { if (ds.sideScreen != null) ds.sideScreen.SetActive(true); });
            }
        }

        private static Rect Grow(Rect r, float dx, float dy) => Rect.MinMaxRect(r.xMin - dx, r.yMin - dy, r.xMax + dx, r.yMax + dy);

        /// <summary>Puts a building left of a UI rect (gap px), bottom of the building at screen y, and frames both.</summary>
        private static IEnumerator BesideUi(Ctx c, GameObject b, Rect ui, float gap, float bottomY)
        {
            Rect br = BuildingRect(b);
            Vector3 p = b.transform.position;   // bottom centre for most buildings
            Vector3 s = Camera.main.WorldToScreenPoint(p);
            float sy = Screen.height - s.y;
            float offsetY = br.yMax - sy;        // bottom of the building below its position
            yield return PutAtScreenX(p, ui.xMin - gap - br.width / 2f, bottomY - offsetY);
        }

        // ================================================================== scenes

        private static IEnumerator ZoomOut(Ctx c)
        {
            WorldContainer w = ClusterManager.Instance.GetWorld(0);
            // As far out as the option allows (default 100; the game stops at 20), with the interface around it.
            // Take this scene first in a session: later scenes carve stages that would show.
            float half = Math.Min((w.maximumBounds.y - w.minimumBounds.y) / 2f + 4f, Options.Instance.ZoomOutMax);
            Feature zoom = Kit.Feature("ZoomOut");
            c.R.Check(zoom != null && zoom.Active, "ZoomOut active");
            yield return Cam(new Vector3((w.minimumBounds.x + w.maximumBounds.x) / 2f, (w.minimumBounds.y + w.maximumBounds.y) / 2f, 0f), half);
            c.O.Append("  zoom ").Append(Camera.main.orthographicSize.ToString("F1", Inv)).Append('\n');
            c.Frame = new Rect(0, 0, Screen.width, Screen.height);
            c.MinWidth = Screen.width;
            c.Pad = 0f;
        }

        private static IEnumerator SensorLimits(Ctx c)
        {
            yield return Carve(c);
            GameObject s = Build(c, "LogicPressureSensorGas", 6, 0);
            if (s == null) yield break;
            yield return Kit.Frames(3);
            LogicPressureSensor sensor = s.GetComponent<LogicPressureSensor>();
            sensor.Threshold = sensor.RangeMax * 25f;
            yield return Cam(CellPos(c.Cell(6, 2)), 6f);
            yield return SelectAndWait(s);
            yield return SideFrame(c, s, 160f);
        }

        /// <summary>Fills a block of the stage's air with germs of one type.</summary>
        private static void GermAir(Ctx c, Klei.AI.Disease germ, int x0, int y0, int x1, int y1, int count)
        {
            byte idx = Db.Get().Diseases.GetIndex(germ.id);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    SimMessages.ReplaceElement(c.Cell(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f, idx, count);
        }

        private static IEnumerator GermOverlayFilter(Ctx c)
        {
            yield return Carve(c);
            GermAir(c, Db.Get().Diseases.SlimeGerms, 1, 1, 12, 9, 60000);
            GermAir(c, Db.Get().Diseases.FoodGerms, 13, 1, 26, 9, 40000);
            yield return Kit.Frames(10);
            yield return Cam(CellPos(c.Cell(14, 5)), 10f);
            yield return Overlay(OverlayModes.Disease.ID);
            byte slime = Db.Get().Diseases.GetIndex(Db.Get().Diseases.SlimeGerms.id);
            GravitasToolkit.Features.GermOverlayFilter.Toggle(slime);
            c.Undo.Add(() => GravitasToolkit.Features.GermOverlayFilter.Toggle(slime));
            yield return Kit.Frames(10);
            Rect rows = OverlayLegend.Instance.activeUnitObjs.Select(u => UiRect(u.transform)).Aggregate(Union);
            Rect whole = UiRect(OverlayLegend.Instance.transform);
            Rect legend = Rect.MinMaxRect(whole.xMin, rows.yMin, whole.xMax, rows.yMax);
            yield return PutAtScreenX(CellPos(c.Cell(13, 5)), legend.xMin - 300f, legend.center.y);
            c.Add(legend);
            c.Add(CellsRect(c, 10, 4, 16, 7));
            c.AnchorRight = true;
            c.MinWidth = 0;
        }

        private static IEnumerator GermSensorFilter(Ctx c)
        {
            yield return Carve(c);
            GameObject s = Build(c, "LogicDiseaseSensor", 6, 0);
            if (s == null) yield break;
            GermAir(c, Db.Get().Diseases.SlimeGerms, 1, 0, 12, 6, 60000);
            yield return Kit.Frames(10);
            s.GetComponent<GravitasToolkit.Features.GermSensorExclusions>().Set(Db.Get().Diseases.SlimeGerms.IdHash, true);
            yield return Cam(CellPos(c.Cell(6, 3)), 6f);
            yield return SelectAndWait(s);
            var list = Kit.SideScreen<GravitasToolkit.Features.GermSensorSideScreen>();
            if (!c.R.Check(list != null, "germ type list shown")) yield break;
            Rect ui = UiRect(list.transform);
            yield return BesideUi(c, s, ui, 160f, ui.yMax - 30f);
            c.Add(UiRect(list.transform));
            c.Add(BuildingRect(s));
            c.AnchorRight = true;
            c.MinWidth = 0;
        }

        private static IEnumerator GeyserCalculator(Ctx c)
        {
            yield return Carve(c);
            GameObject g = SpawnPrefab("GeyserGeneric_hot_water", c.Cell(10, 0), Grid.SceneLayer.BuildingBack);
            if (!c.R.Check(g != null, "geyser spawned")) yield break;
            yield return Kit.Frames(10);
            Studyable study = g.GetComponent<Studyable>();
            if (study != null)
            {
                bool ib = DebugHandler.InstantBuildMode;
                DebugHandler.InstantBuildMode = true;
                study.ToggleStudyChore();
                DebugHandler.InstantBuildMode = ib;
            }
            yield return Cam(CellPos(c.Cell(10, 2)), 6f);
            yield return SelectAndWait(g);
            DetailsScreen ds = DetailsScreen.Instance;
            HideSideScreen(c);
            // Scroll the panel to its end, so the last lines of Effects are not under the priority bar.
            foreach (UnityEngine.UI.ScrollRect sr in ds.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(false))
            {
                sr.verticalNormalizedPosition = 0f;
            }
            yield return Kit.Frames(5);
            List<Rect> lines = TextRects(ds.gameObject, t => t.IndexOf("eruption", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("dorman", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("Output", StringComparison.Ordinal) >= 0);
            c.O.Append("  geyser lines ").Append(lines.Count).Append('\n');
            if (lines.Count > 0)
            {
                Rect u = lines.Aggregate(Union);
                Rect det = DetailsRect().Value;
                u = Rect.MinMaxRect(det.xMin, u.yMin - 40f, det.xMax, u.yMax + 6f);
                yield return BesideUi(c, g, u, 120f, u.yMax);
                lines = TextRects(ds.gameObject, t => t.IndexOf("eruption", StringComparison.OrdinalIgnoreCase) >= 0
                    || t.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("dorman", StringComparison.OrdinalIgnoreCase) >= 0
                    || t.IndexOf("Output", StringComparison.Ordinal) >= 0);
                u = lines.Aggregate(Union);
                c.Add(Rect.MinMaxRect(det.xMin, u.yMin - 40f, det.xMax, u.yMax + 6f));
                c.AnchorRight = true;
            }
            c.Add(BuildingRect(g));
            c.MinWidth = 0;
        }

        private static IEnumerator FilterableCompost(Ctx c)
        {
            yield return Carve(c);
            GameObject b = Build(c, "Compost", 6, 0);
            if (b == null) yield break;
            yield return Cam(CellPos(c.Cell(6, 2)), 6f);
            yield return SelectAndWait(b);
            yield return SideFrame(c, b);
        }

        /// <summary>Building just left of its side screen, bottoms level, crop flush with the side screen's right edge.</summary>
        private static IEnumerator SideFrame(Ctx c, GameObject b, float gap = 180f)
        {
            Rect? side = SideScreenRect();
            c.O.Append("  side screen ").Append(side.HasValue ? R(side.Value) : "none").Append(" details ").Append(DetailsRect().HasValue ? R(DetailsRect().Value) : "none").Append('\n');
            if (side.HasValue)
            {
                yield return BesideUi(c, b, side.Value, gap, side.Value.yMax - 30f);
                side = SideScreenRect();
                c.Add(side.Value);
                c.AnchorRight = true;
            }
            c.Add(BuildingRect(b));
            c.MinWidth = 0;
        }

        /// <summary>Building left of the details panel, beside one of its buttons; frames the building and the button.</summary>
        private static IEnumerator ButtonFrame(Ctx c, GameObject b, string label, float gap = 160f, float lift = 0f)
        {
            HideSideScreen(c);
            yield return Kit.Frames(3);
            Rect? button = ButtonRect(DetailsScreen.Instance.gameObject, label);
            if (!c.R.Check(button.HasValue, c.Id + ": button '" + label + "' shown")) yield break;
            Rect det = DetailsRect().Value;
            yield return BesideUi(c, b, det, gap, button.Value.yMax + 20f - lift);
            button = ButtonRect(DetailsScreen.Instance.gameObject, label);
            c.Add(BuildingRect(b));
            c.Add(button.Value);
            c.MinWidth = 0;
            c.AnchorBottom = true;
        }

        private static IEnumerator BottlerAutoDrop(Ctx c)
        {
            yield return Carve(c);
            GameObject b = Build(c, "LiquidBottler", 6, 0);
            if (b == null) yield break;
            yield return Cam(CellPos(c.Cell(6, 2)), 6f);
            yield return SelectAndWait(b);
            yield return ButtonFrame(c, b, "Auto-Drop");
        }

        private static IEnumerator StorageCapacity(Ctx c)
        {
            SetOption(c, "StorageCapacitySolid", 4f);
            yield return Carve(c);
            GameObject b = Build(c, "StorageLocker", 6, 0);
            if (b == null) yield break;
            yield return Cam(CellPos(c.Cell(6, 2)), 6f);
            yield return SelectAndWait(b);
            // Only the capacity part of the side screen: its header down to the slider.
            Rect? side = SideScreenRect();
            List<Rect> header = TextRects(DetailsScreen.Instance.sideScreen, t => t.IndexOf("Capacity", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!c.R.Check(side.HasValue && header.Count > 0, "capacity control shown")) yield break;
            Rect part = Rect.MinMaxRect(side.Value.xMin, header[0].yMin - 8f, side.Value.xMax, side.Value.yMax);
            yield return BesideUi(c, b, part, 140f, part.yMax - 10f);
            side = SideScreenRect();
            header = TextRects(DetailsScreen.Instance.sideScreen, t => t.IndexOf("Capacity", StringComparison.OrdinalIgnoreCase) >= 0);
            c.Add(Rect.MinMaxRect(side.Value.xMin, header[0].yMin - 8f, side.Value.xMax, side.Value.yMax));
            c.Add(BuildingRect(b));
            c.AnchorRight = true;
            c.AnchorBottom = true;
            c.MinWidth = 0;
        }

        private static IEnumerator PortScene(Ctx c, string defId, HashedString overlay, string pipeDef, ConduitType type, bool output, int pdx, int pdy)
        {
            yield return Carve(c);
            GameObject b = Build(c, defId, 12, 0);
            if (b == null) yield break;
            yield return Kit.Frames(5);
            yield return Cam(CellPos(c.Cell(12, 3)), 7f);
            int port = PortCell(b, type, output);
            if (c.R.Check(port >= 0, c.Id + ": port found"))
            {
                yield return PipeFrom(pipeDef, port, pdx, pdy);
                Vector2I p = Grid.CellToXY(port);
                c.Add(CellRect(Grid.XYToCell(p.x + pdx, p.y + pdy)));
            }
            yield return Overlay(overlay);
            Rect br = BuildingRect(b);
            c.Add(Grow(br, 30f, 30f));
            c.MinWidth = 0;
        }

        private static IEnumerator PipedSuperComputer(Ctx c) =>
            PortScene(c, "AdvancedResearchCenter", OverlayModes.LiquidConduits.ID, "LiquidConduit", ConduitType.Liquid, false, -4, 0);

        private static IEnumerator PipedSodaFountain(Ctx c) =>
            PortScene(c, "SodaFountain", OverlayModes.GasConduits.ID, "GasConduit", ConduitType.Gas, false, -4, 0);

        private static IEnumerator SweepyDockPorts(Ctx c)
        {
            yield return Carve(c);
            GameObject b = Build(c, "SweepBotStation", 12, 0);
            if (b == null) yield break;
            yield return Kit.Frames(5);
            yield return Cam(CellPos(c.Cell(12, 3)), 7f);
            int rail = SecondaryPortCell(b, ConduitType.Solid, true);
            int pipe = SecondaryPortCell(b, ConduitType.Liquid, true);
            c.O.Append("  rail port ").Append(rail).Append(" pipe port ").Append(pipe).Append('\n');
            if (rail >= 0) { yield return PipeFrom("SolidConduit", rail, 4, 0); c.Add(CellRect(Grid.OffsetCell(rail, 4, 0))); }
            if (pipe >= 0) { yield return PipeFrom("LiquidConduit", pipe, -4, 0); c.Add(CellRect(Grid.OffsetCell(pipe, -4, 0))); }
            yield return Overlay(OverlayModes.SolidConveyor.ID);
            c.Add(Grow(BuildingRect(b), 30f, 30f));
            c.MinWidth = 0;
        }

        private static IEnumerator SuitTrashOutput(Ctx c)
        {
            yield return Carve(c);
            Build(c, "SuitMarker", 10, 0);
            GameObject dock = Build(c, "SuitLocker", 11, 0);
            GameObject dock2 = Build(c, "SuitLocker", 12, 0);
            if (dock == null) yield break;
            yield return Kit.Frames(5);
            yield return Cam(CellPos(c.Cell(12, 3)), 6f);
            int rail = SecondaryPortCell(dock2 ?? dock, ConduitType.Solid, true);
            int gas = SecondaryPortCell(dock2 ?? dock, ConduitType.Gas, true);
            c.O.Append("  rail port ").Append(rail).Append(" gas port ").Append(gas).Append('\n');
            if (rail >= 0) { yield return PipeFrom("SolidConduit", rail, 5, 0); c.Add(CellRect(Grid.OffsetCell(rail, 5, 0))); }
            yield return Overlay(OverlayModes.SolidConveyor.ID);
            c.Add(CellsRect(c, 9, 0, 13, 3));
            c.MinWidth = 0;
        }

        private static IEnumerator BetterAirFilters(Ctx c)
        {
            yield return Carve(c, 10, 5);
            // Floor, left wall, ceiling, right wall.
            Build(c, "AirFilter", 4, 0, Orientation.Neutral);
            Build(c, "AirFilter", 0, 2, Orientation.R90);
            Build(c, "AirFilter", 5, 4, Orientation.R180);
            Build(c, "AirFilter", 9, 2, Orientation.R270);
            yield return Kit.Frames(5);
            HideHud(c);
            yield return Cam(Mid(c, 5f, 2.5f), 4.2f);
            c.Add(CellsRect(c, -1, -1, 10, 5));
        }

        private static IEnumerator TubeCrossings(Ctx c)
        {
            yield return Carve(c);
            for (int y = 0; y < 7; y++) Build(c, "Ladder", 8, y);
            for (int y = 0; y < 7; y++) Build(c, "FirePole", 12, y);
            yield return Kit.Frames(3);
            yield return Cam(CellPos(c.Cell(10, 3)), 6f);
            yield return Kit.DragUtility("TravelTube", Row(c, 4, 16, 3));
            yield return Kit.Frames(5);
            HideHud(c);
            c.Add(CellsRect(c, 5, 0, 15, 6));
        }

        private static IEnumerator DrywallHidesPipes(Ctx c)
        {
            yield return Carve(c);
            yield return Cam(CellPos(c.Cell(10, 3)), 6f);
            yield return Kit.DragUtility("LiquidConduit", Row(c, 2, 18, 2));
            yield return Kit.DragUtility("GasConduit", Row(c, 2, 18, 4));
            yield return Kit.DragUtility("Wire", Row(c, 2, 18, 3));
            for (int x = 10; x <= 18; x++)
            {
                for (int y = 0; y <= 6; y++)
                {
                    Build(c, "ExteriorWall", x, y);
                }
            }
            yield return Kit.Frames(5);
            HideHud(c);
            c.Add(CellsRect(c, 3, 0, 14, 6));
        }

        private static IEnumerator BuildableBackwall(Ctx c)
        {
            yield return Carve(c);
            string id = "GravitasToolkit_NaturalBackwall";
            BuildingDef def = Assets.GetBuildingDef(id);
            if (!c.R.Check(def != null, "Natural Backwall def")) yield break;
            Tag[] sand = { SimHashes.SandStone.CreateTag() };
            Tag[] granite = { SimHashes.Granite.CreateTag() };
            for (int x = 4; x <= 16; x++)
            {
                for (int y = 0; y <= 6; y++)
                {
                    if (x + y < 12) continue;   // a diagonal edge, so the wall reads as built
                    Build(c, id, x, y, Orientation.Neutral, x < 10 ? sand : granite);
                }
            }
            yield return Kit.Frames(10);
            HideHud(c);
            yield return Cam(CellPos(c.Cell(10, 3)), 6f);
            c.Add(CellsRect(c, 3, 0, 17, 6));
        }

        private static IEnumerator LogicLabels(Ctx c)
        {
            yield return Carve(c);
            GameObject t = Build(c, "LogicTemperatureSensor", 6, 0);
            GameObject p = Build(c, "LogicPressureSensorGas", 8, 0);
            Build(c, "LogicTimerSensor", 10, 0);
            Build(c, "LogicGateBUFFER", 12, 0);
            Build(c, "LogicCounter", 15, 0);
            yield return Kit.Frames(5);
            if (t != null) { var ts = t.GetComponent<LogicTemperatureSensor>(); ts.Threshold = 303.15f; ts.ActivateAboveThreshold = true; }
            if (p != null) { var ps = p.GetComponent<LogicPressureSensor>(); ps.Threshold = 1.5f; ps.ActivateAboveThreshold = false; }
            yield return Cam(CellPos(c.Cell(10, 1)), 5f);
            yield return Overlay(OverlayModes.Logic.ID);
            HideHud(c);
            yield return Kit.Frames(10);
            c.Add(CellsRect(c, 5, -1, 15, 2));
        }

        private static IEnumerator BuildingRanges(Ctx c)
        {
            yield return Carve(c);
            GameObject b = Build(c, "GasPump", 8, 1);
            if (b == null) b = Build(c, "GasPump", 8, 0);
            if (b == null) yield break;
            yield return Cam(CellPos(c.Cell(8, 2)), 6f);
            yield return SelectAndWait(b);
            HideHud(c);
            yield return Kit.Frames(5);
            c.Add(CellsRect(c, 4, -1, 12, 4));
        }

        private static IEnumerator MiniPodDeconstruct(Ctx c)
        {
            yield return Carve(c);
            GameObject b = Build(c, "ExobaseHeadquarters", 8, 0);
            if (b == null) yield break;
            yield return Kit.Frames(5);
            Deconstructable d = b.GetComponent<Deconstructable>();
            c.R.Check(d != null && d.allowDeconstruction, "Mini-Pod deconstructable");
            yield return Cam(CellPos(c.Cell(8, 2)), 9f);
            yield return SelectAndWait(b);
            yield return ButtonFrame(c, b, "Deconstruct", 60f);
        }

        // ---------------------------------------------------------------- batch 2

        private static IEnumerator SandboxTools(Ctx c)
        {
            yield return Carve(c);
            bool sandbox = SaveGame.Instance.sandboxEnabled, active = Game.Instance.SandboxModeActive;
            SaveGame.Instance.sandboxEnabled = true;
            Game.Instance.SandboxModeActive = true;
            c.Undo.Add(() => { SelectTool.Instance.Activate(); Game.Instance.SandboxModeActive = active; SaveGame.Instance.sandboxEnabled = sandbox; });
            yield return Kit.Frames(5);
            var feat = GravitasToolkit.Features.SandboxTools.instance;
            feat.SetFilter(GravitasToolkit.Features.SandboxTools.DestroyFilter.Items);
            c.Undo.Add(() => feat.SetFilter(GravitasToolkit.Features.SandboxTools.DestroyFilter.Everything));
            yield return Backdrop(c);
            PlayerController.Instance.ActivateTool(SandboxDestroyerTool.instance);
            yield return Kit.Frames(8);
            if (!c.R.Check(feat.filterRow != null && feat.filterRow.row != null && feat.filterRow.row.activeInHierarchy, "Destroy choice row shown")) yield break;
            Rect menu = UiRect(SandboxToolParameterMenu.instance.transform);
            c.O.Append("  menu ").Append(R(menu)).Append(" row ").Append(R(UiRect(feat.filterRow.row.transform))).Append('\n');
            c.Add(menu);
            c.MinWidth = 0;
        }

        /// <summary>
        /// A few things lying about on the stage floor, with the camera so the stage fills the lower right of the screen
        /// (behind the tool panels).
        /// </summary>
        private static IEnumerator Backdrop(Ctx c)
        {
            SimHashes[] els = { SimHashes.Sand, SimHashes.Dirt, SimHashes.Cuprite, SimHashes.Algae, SimHashes.SandStone };
            for (int i = 0; i < 10; i++)
            {
                ElementLoader.FindElementByHash(els[i % els.Length]).substance.SpawnResource(Grid.CellToPosCBC(c.Cell(8 + i * 2, 0), Grid.SceneLayer.Ore),
                    40f + 10f * i, 293f, byte.MaxValue, 0);
            }
            Build(c, "StorageLocker", 4, 0);
            Build(c, "ManualGenerator", 24, 0);
            yield return Kit.Frames(5);
            // Stage floor about 8 % above the bottom of the screen, its right part under the right-hand panels.
            float zoom = 7f;
            yield return Cam(new Vector3(c.X0 + 10f, c.Y0 + zoom * 0.84f, 0f), zoom);
        }

        private static IEnumerator SweepByType(Ctx c)
        {
            yield return Carve(c);
            yield return Backdrop(c);
            PlayerController.Instance.ActivateTool(ClearTool.Instance);
            yield return Kit.Frames(8);
            GameObject panel = GravitasToolkit.Features.SweepByType.panel;
            if (!c.R.Check(panel != null && panel.activeInHierarchy, "sweep filter panel shown")) yield break;
            c.Add(UiRect(panel.transform));
            c.MinWidth = 0;
        }

        private static IEnumerator DebrisCard(Ctx c)
        {
            yield return Carve(c);
            int cell = c.Cell(8, 0);
            Vector3 pos = Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore);
            void Drop(SimHashes id, float kg, float tC) => ElementLoader.FindElementByHash(id).substance.SpawnResource(pos, kg, tC + 273.15f, byte.MaxValue, 0);
            Drop(SimHashes.Sand, 120f, 20f); Drop(SimHashes.Sand, 80f, 30f); Drop(SimHashes.Sand, 50.5f, 25f);
            Drop(SimHashes.Dirt, 200f, 22f); Drop(SimHashes.Dirt, 10f, 22f);
            Drop(SimHashes.Algae, 33f, 18f);
            Drop(SimHashes.Cuprite, 400f, 40f);
            for (int i = 0; i < 2; i++)
            {
                GameObject seed = Util.KInstantiate(Assets.GetPrefab("BasicSingleHarvestPlantSeed"), pos);
                seed.SetActive(true);
            }
            yield return Kit.Frames(5);
            var here = new List<string>();
            foreach (Pickupable p in Components.Pickupables.Items)
            {
                if (p != null && Grid.PosToCell(p) == cell) here.Add(p.PrefabID().Name);
            }
            c.O.Append("  on the cell: ").Append(string.Join(", ", here.ToArray())).Append('\n');
            yield return Cam(CellPos(Grid.OffsetCell(cell, 4, -1)), 4f);
            yield return Kit.HoverAt(pos + new Vector3(0f, 0.08f, 0f), 15);
            c.Undo.Add(ToolkitProbe.VirtualInput.ReleaseAll);
            c.O.Append("  card: ").Append(Kit.HoverText().Replace("\n", " / ")).Append('\n');
            Rect cr = CellRect(cell);
            c.Add(Grow(cr, 60f, 60f));
            Rect? card = HoverCardRect();
            c.O.Append("  card rect ").Append(card.HasValue ? R(card.Value) : "none").Append('\n');
            if (card.HasValue) c.Add(card.Value);
            c.MinWidth = 0;
        }

        /// <summary>The drawn hover cards (the visible images on the hover-text canvas), or null.</summary>
        private static Rect? HoverCardRect()
        {
            Canvas canvas = GameScreenManager.Instance.ssHoverTextCanvas.GetComponent<Canvas>();
            Rect? all = null;
            foreach (UnityEngine.UI.Image img in canvas.GetComponentsInChildren<UnityEngine.UI.Image>(false))
            {
                if (!img.isActiveAndEnabled || img.color.a < 0.05f) continue;
                Rect r = UiRect(img.transform);
                if (r.width < 4f || r.height < 4f || r.width > Screen.width * 0.6f) continue;
                all = all.HasValue ? Union(all.Value, r) : r;
            }
            return all;
        }

        private static IEnumerator MuteAlerts(Ctx c)
        {
            yield return Carve(c);
            GameObject b = Build(c, "LiquidBottler", 6, 0);
            if (b == null) yield break;
            yield return Cam(CellPos(c.Cell(6, 2)), 6f);
            yield return SelectAndWait(b);
            // Lifted so the alert icon under the building is in the picture.
            yield return ButtonFrame(c, b, "Mute Alerts", 160f, 150f);
            Rect br = BuildingRect(b);
            c.Add(new Rect(br.x, br.yMax, br.width, br.height * 0.45f));
        }

        private static IEnumerator PipPlantOverlay(Ctx c)
        {
            yield return Carve(c);
            // Some uneven natural ground and a ledge, so the overlay has something to say.
            for (int x = 14; x < 22; x++) SimMessages.ReplaceAndDisplaceElement(c.Cell(x, 0), SimHashes.Dirt, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            for (int x = 3; x < 9; x++) SimMessages.ReplaceAndDisplaceElement(c.Cell(x, 4), SimHashes.SandStone, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            yield return Kit.Frames(10);
            SpawnPrefab("Squirrel", c.Cell(11, 0));
            SpawnPrefab("BasicSingleHarvestPlant", c.Cell(16, 1), Grid.SceneLayer.BuildingBack);
            yield return Kit.Frames(5);
            yield return Cam(CellPos(c.Cell(12, 4)), 9f);
            yield return Overlay(GravitasToolkit.Features.PipPlantOverlay.ModeId);
            HideHud(c);
            yield return Kit.Frames(10);
            c.Add(CellsRect(c, 1, -1, 23, 8));
        }

        private static IEnumerator AutoSuitDelivery(Ctx c)
        {
            yield return Carve(c);
            GameObject marker = Build(c, "SuitMarker", 6, 0);
            Build(c, "SuitLocker", 7, 0);
            Build(c, "SuitLocker", 8, 0);
            if (marker == null) yield break;
            yield return Kit.Frames(5);
            yield return Cam(CellPos(c.Cell(7, 2)), 5f);
            yield return SelectAndWait(marker);
            HideSideScreen(c);
            c.AnchorBottom = true;
            yield return Kit.Frames(3);
            Rect? button = ButtonRect(DetailsScreen.Instance.gameObject, "Auto-Deliver");
            if (!c.R.Check(button.HasValue, "Auto-Deliver Suits button")) yield break;
            Rect det = DetailsRect().Value;
            yield return PutAtScreenX(CellPos(c.Cell(7, 0)), det.xMin - 260f, button.Value.yMax - 40f);
            c.Add(CellsRect(c, 5, 0, 9, 3));
            c.Add(ButtonRect(DetailsScreen.Instance.gameObject, "Auto-Deliver").Value);
            c.MinWidth = 0;
        }

        private static IEnumerator RobotBoosters(Ctx c)
        {
            yield return Carve(c);
            GameObject bot = SpawnPrefab("MorbRover", c.Cell(8, 0));
            if (!c.R.Check(bot != null, "Biobot spawned")) yield break;
            yield return Kit.Frames(10);
            SpawnPrefab("Booster_Dig1", c.Cell(5, 0), Grid.SceneLayer.Ore);
            yield return Cam(CellPos(c.Cell(8, 2)), 5f);
            yield return SelectAndWait(bot);
            c.O.Append("  side screens: ").Append(string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray())).Append('\n');
            Rect? side = SideScreenRect();
            if (side.HasValue)
            {
                yield return PutAtScreenX(bot.transform.position, side.Value.xMin - 180f, side.Value.yMax - 40f);
                c.Add(SideScreenRect().Value);
                c.AnchorRight = true;
            }
            c.Add(Grow(WorldRect(bot.transform.position.x - 1f, bot.transform.position.y, bot.transform.position.x, bot.transform.position.y + 1f), 10f, 10f));
            c.MinWidth = 0;
        }

        private static IEnumerator MaterialFinder(Ctx c)
        {
            yield return Carve(c);
            Tag[] sand = { SimHashes.SandStone.CreateTag() };
            Tag[] granite = { SimHashes.Granite.CreateTag() };
            for (int x = 2; x < 22; x++) Build(c, "Tile", x, 3, Orientation.Neutral, x % 5 == 0 ? sand : granite);
            Build(c, "StorageLocker", 4, 0, Orientation.Neutral, sand);
            Build(c, "StorageLocker", 8, 0, Orientation.Neutral, granite);
            Build(c, "ManualGenerator", 12, 0, Orientation.Neutral, sand);
            Build(c, "Bed", 17, 0, Orientation.Neutral);
            for (int y = 0; y < 3; y++) Build(c, "Ladder", 21, y, Orientation.Neutral, sand);
            yield return Kit.Frames(5);
            yield return Cam(CellPos(c.Cell(12, 2)), 9f);
            yield return Overlay(OverlayModes.TileMode.ID);
            yield return Kit.Frames(5);
            GravitasToolkit.Features.MaterialFinder.OnMaterialClicked(SimHashes.SandStone.CreateTag());
            yield return Kit.Frames(10);
            GameObject panel = GravitasToolkit.Features.MaterialFinder.panel;
            if (!c.R.Check(panel != null && panel.activeInHierarchy, "material picker shown")) yield break;
            Rect pr = UiRect(panel.transform);
            c.O.Append("  panel ").Append(R(pr)).Append('\n');
            yield return PutAtScreenX(CellPos(c.Cell(21, 0)), pr.xMin - 80f, pr.yMax - 30f);
            c.Add(UiRect(panel.transform));
            c.Add(CellsRect(c, 8, 0, 21, 3));
            c.AnchorRight = true;
            c.MinWidth = 0;
        }

        private static IEnumerator CritterInventory(Ctx c)
        {
            yield return Carve(c);
            string[] kinds = { "Hatch", "Hatch", "Hatch", "Squirrel", "Squirrel", "HatchBaby", "Drecko", "Puft", "Puft" };
            for (int i = 0; i < kinds.Length; i++) SpawnPrefab(kinds[i], c.Cell(3 + i * 2, 0));
            yield return Kit.Frames(10);
            AllResourcesScreen screen = AllResourcesScreen.Instance;
            screen.Show(true);
            c.Undo.Add(() => screen.Show(false));
            yield return Kit.Frames(10);
            var sr = screen.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            sr.verticalNormalizedPosition = 0f;
            yield return Kit.Frames(5);
            c.Add(UiRect(screen.transform));
            c.MinWidth = 0;
        }

        private static IEnumerator SpacePoiInfo(Ctx c)
        {
            List<ClusterGridEntity> all = UnityEngine.Object.FindObjectsByType<ClusterGridEntity>(FindObjectsSortMode.None)
                .Where(e => e.GetComponent<HarvestablePOIClusterGridEntity>() != null).ToList();
            if (!all.Any(e => ClusterGrid.Instance.IsCellVisible(e.Location)) && all.Count > 0)
            {
                // A young colony has seen none yet: reveal the one nearest the start asteroid (the colony is never saved).
                AxialI home = ClusterManager.Instance.GetWorld(0).GetMyWorldLocation();
                ClusterGridEntity near = all.OrderBy(e => AxialUtil.GetDistance(home, e.Location)).First();
                SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>().RevealLocation(near.Location, 0);
                yield return Kit.Frames(5);
            }
            List<ClusterGridEntity> pois = all.Where(e => ClusterGrid.Instance.IsCellVisible(e.Location)).OrderBy(e => e.name).ToList();
            c.O.Append("  visible harvestable POIs: ").Append(pois.Count).Append('\n');
            if (!c.R.Check(pois.Count > 0, "a visible space POI")) yield break;
            ClusterGridEntity poi = pois[0];
            ManagementMenu.Instance.OpenClusterMap();
            c.Undo.Add(() => ManagementMenu.Instance.CloseAll());
            yield return Kit.Frames(10);
            ClusterMapSelectTool.Instance.Select(poi.GetComponent<KSelectable>(), true);
            yield return Kit.Frames(15);
            var sis = UnityEngine.Object.FindObjectsByType<SimpleInfoScreen>(FindObjectsSortMode.None).FirstOrDefault();
            if (!c.R.Check(sis != null && sis.spacePOIPanel != null, "POI panel")) yield break;
            c.Add(UiRect(sis.spacePOIPanel.transform));
            c.AnchorRight = true;
            c.MinWidth = 0;
        }

        // ---------------------------------------------------------------- batch 3

        /// <summary>A discovered material for def's first ingredient that the colony has less of than one build needs.</summary>
        private static Tag ShortMaterial(BuildingDef def)
        {
            WorldInventory inv = ClusterManager.Instance.activeWorld.worldInventory;
            Tag best = Tag.Invalid;
            foreach (Tag t in MaterialSelector.GetValidMaterials(def.CraftRecipe.Ingredients[0].tag))
            {
                if (DiscoveredResources.Instance.IsDiscovered(t) && inv.GetAmount(t, true) < def.Mass[0])
                {
                    best = t;
                    if (inv.GetAmount(t, true) > 0f) break;   // prefer one with a little in stock (red amount)
                }
            }
            return best;
        }

        private static IEnumerator OpenBuildCard(Ctx c, BuildingDef def)
        {
            ProductInfoScreen card = PlanScreen.Instance.ProductInfoScreen;
            if (card.currentDef != null)
            {
                card.Close();
                SelectTool.Instance.Activate();
                yield return Kit.Frames(3);
            }
            PlanScreen.Instance.CopyBuildingOrder(def, "DEFAULT_FACADE");
            c.Undo.Add(() => { if (PlanScreen.Instance.ProductInfoScreen.currentDef != null) PlanScreen.Instance.ProductInfoScreen.Close(); SelectTool.Instance.Activate(); });
            yield return Kit.Frames(8);
        }

        private static IEnumerator PlanWithoutMaterials(Ctx c)
        {
            SetOption(c, "PlanWithoutMaterials", true);
            yield return Carve(c);
            BuildingDef def = Assets.GetBuildingDef("Tile");
            Tag shortMat = ShortMaterial(def);
            c.O.Append("  short material ").Append(shortMat).Append('\n');
            if (!c.R.Check(shortMat.IsValid, "a short material")) yield break;
            // A bridge of orders with it, waiting for the material.
            yield return Cam(new Vector3(c.X0 + 9f, c.Y0 + 3f, 0f), 6f);
            yield return OpenBuildCard(c, def);
            MaterialSelector sel = PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.materialSelectors[0];
            sel.TrySelectMaterial(shortMat, def.CraftRecipe);
            yield return Kit.Frames(5);
            for (int x = 4; x <= 14; x++)
            {
                yield return Kit.ClickWorld(CellPos(c.Cell(x, 3)));
            }
            yield return Kit.Frames(5);
            Rect card = UiRect(PlanScreen.Instance.ProductInfoScreen.transform);
            c.O.Append("  card ").Append(R(card)).Append('\n');
            // Orders just right of the card.
            yield return PutAtScreenX(CellPos(c.Cell(4, 3)), card.xMax + 120f, card.center.y);
            c.Add(UiRect(PlanScreen.Instance.ProductInfoScreen.transform));
            c.Add(CellsRect(c, 4, 2, 10, 4));
            c.MinWidth = 0;
        }

        private static IEnumerator MaterialProperties(Ctx c)
        {
            yield return Carve(c);
            // Granite in stock, so the card selects it and shows its effects.
            ElementLoader.FindElementByHash(SimHashes.Granite).substance.SpawnResource(Grid.CellToPosCBC(c.Cell(4, 0), Grid.SceneLayer.Ore), 1500f, 293f, byte.MaxValue, 0);
            Kit.Unpause();
            yield return Kit.RealSeconds(1.5f);
            Kit.Pause();
            yield return Cam(new Vector3(c.X0 + 9f, c.Y0 + 3f, 0f), 6f);
            BuildingDef def = Assets.GetBuildingDef("Tile");
            yield return OpenBuildCard(c, def);
            MaterialSelector sel = PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.materialSelectors[0];
            WorldInventory inv = ClusterManager.Instance.activeWorld.worldInventory;
            Tag most = MaterialSelector.GetValidMaterials(def.CraftRecipe.Ingredients[0].tag).Where(x => DiscoveredResources.Instance.IsDiscovered(x))
                .OrderByDescending(x => inv.GetAmount(x, true)).FirstOrDefault();
            c.O.Append("  most in stock: ").Append(most).Append(" ").Append(most.IsValid ? inv.GetAmount(most, true).ToString("F0", Inv) : "-").Append(" kg\n");
            if (!most.IsValid || inv.GetAmount(most, true) < def.Mass[0])
            {
                // Nothing in stock yet in a young colony: let the card select one anyway.
                SetOption(c, "PlanWithoutMaterials", true);
                yield return OpenBuildCard(c, def);
                sel = PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.materialSelectors[0];
                most = SimHashes.Granite.CreateTag();
            }
            sel.TrySelectMaterial(most, def.CraftRecipe);
            yield return Kit.Frames(8);
            GameObject root = PlanScreen.Instance.ProductInfoScreen.gameObject;
            List<Rect> lines = TextRects(root, t => t.IndexOf("Conductivity", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("Heat Capacity", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("Melt", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("Material Properties", StringComparison.OrdinalIgnoreCase) >= 0);
            c.O.Append("  property lines ").Append(lines.Count).Append('\n');
            Rect card = UiRect(root.transform);
            if (lines.Count > 0)
            {
                Rect u = lines.Aggregate(Union);
                // From the material buttons down to the last property line, across the card.
                Rect buttons = UiRect(sel.transform);
                c.Add(Rect.MinMaxRect(card.xMin, Mathf.Min(buttons.yMin, u.yMin) - 10f, card.xMax, u.yMax + 2f));
                c.AnchorBottom = true;
            }
            else
            {
                c.Add(card);
            }
            c.MinWidth = 0;
        }

        private static IEnumerator SkillQueue(Ctx c)
        {
            MinionIdentity dupe = Kit.Dupes().Where(m => m.GetMyWorldId() == 0 && m.model == GameTags.Minions.Models.Standard)
                .OrderBy(m => m.GetComponent<MinionResume>().SkillsMastered).FirstOrDefault();
            if (!c.R.Check(dupe != null, "a Duplicant")) yield break;
            MinionResume res = dupe.GetComponent<MinionResume>();
            var list = dupe.GetComponent<GravitasToolkit.Features.SkillQueueList>().SkillIds;
            var saved = new List<string>(list);
            c.Undo.Add(() => { list.Clear(); list.AddRange(saved); ManagementMenu.Instance.CloseAll(); });
            list.Clear();
            // Mining II/III and Building chain: queue a tier-3 skill with its missing prerequisites.
            Database.Skill target = Db.Get().Skills.resources.Where(s => !s.deprecated && s.tier >= 2 && Game.IsCorrectDlcActiveForCurrentSave(s)
                    && (string.IsNullOrEmpty(s.requiredDuplicantModel) || s.requiredDuplicantModel == dupe.model.Name) && !res.HasMasteredSkill(s.Id) && res.IsAbleToLearnSkill(s.Id))
                .OrderByDescending(s => s.tier).FirstOrDefault(s => s.Id.StartsWith("Mining") || s.Id.StartsWith("Building"));
            if (!c.R.Check(target != null, "a skill to queue")) yield break;
            var chain = new List<string>();
            void Add(Database.Skill s)
            {
                foreach (string p in s.priorSkills) if (!res.HasMasteredSkill(p)) Add(Db.Get().Skills.Get(p));
                if (!chain.Contains(s.Id)) chain.Add(s.Id);
            }
            Add(target);
            list.AddRange(chain);
            ManagementMenu.Instance.OpenSkills(dupe);
            yield return Kit.Frames(10);
            SkillsScreen screen = ManagementMenu.Instance.skillsScreen;
            screen.RefreshAll();
            yield return Kit.Frames(10);
            c.O.Append("  queued ").Append(string.Join(", ", chain.ToArray())).Append('\n');
            Rect? u = null;
            foreach (string id in chain.Take(2))
            {
                SkillWidget w = screen.GetSkillWidget(id);
                if (w == null) continue;
                Rect r = UiRect(w.transform);
                u = u.HasValue ? Union(u.Value, r) : r;
            }
            if (!c.R.Check(u.HasValue, "queued skills on screen")) yield break;
            c.Add(Grow(u.Value, 40f, 40f));
            c.MinWidth = 760;
        }

        private static CharacterContainer PodCard()
        {
            if (ImmigrantScreen.instance == null || ImmigrantScreen.instance.containers == null) return null;
            return ImmigrantScreen.instance.containers.OfType<CharacterContainer>().FirstOrDefault(x => x != null && x.isActiveAndEnabled);
        }

        private static IEnumerator OpenPod(Ctx c)
        {
            ImmigrantScreen.InitializeImmigrantScreen(Components.Telepads[0]);
            c.Undo.Add(() => { if (ImmigrantScreen.instance != null) ImmigrantScreen.instance.Show(false); });
            yield return Kit.Frames(15);
        }

        private static IEnumerator DupeGeneration(Ctx c)
        {
            SetOption(c, "DupeGeneration", GravitasToolkit.Features.DupeGeneration.DupeEditingMode.ColonyStartAndPod);
            yield return OpenPod(c);
            CharacterContainer card = ImmigrantScreen.instance.containers.OfType<CharacterContainer>()
                .FirstOrDefault(x => x != null && x.isActiveAndEnabled && x.stats.personality.model != GameTags.Minions.Models.Bionic) ?? PodCard();
            if (!c.R.Check(card != null, "a pod card")) yield break;
            var ed = GravitasToolkit.Features.DupeGeneration.Ui.DupeEditor.Open(card);
            c.Undo.Add(() => GravitasToolkit.Features.DupeGeneration.Ui.DupeEditor.Current?.Close());
            yield return Kit.Frames(10);
            if (!c.R.Check(ed != null, "editor open")) yield break;
            c.Add(UiRect(ed.window));
            c.MinWidth = 0;
        }

        private static IEnumerator BionicStressReactions(Ctx c)
        {
            if (!c.R.Check(Game.IsDlcActiveForCurrentSave("DLC3_ID"), "Bionic Booster Pack in this colony")) yield break;
            SetOption(c, "DupeGeneration", GravitasToolkit.Features.DupeGeneration.DupeEditingMode.ColonyStartAndPod);
            SetOption(c, "DupeGenerationPodReroll", true);
            yield return OpenPod(c);
            CharacterContainer card = PodCard();
            if (!c.R.Check(card != null, "a pod card")) yield break;
            var ed = GravitasToolkit.Features.DupeGeneration.Ui.DupeEditor.Open(card);
            c.Undo.Add(() => GravitasToolkit.Features.DupeGeneration.Ui.DupeEditor.Current?.Close());
            yield return Kit.Frames(10);
            if (!c.R.Check(ed != null && ed.Session.CanReroll, "editor open with rerolls")) yield break;
            List<Tag> saved = card.permittedModels;
            card.permittedModels = new List<Tag> { GameTags.Minions.Models.Bionic };
            for (int i = 0; i < 10 && !ed.Session.Bionic; i++) ed.RerollDuplicant();
            card.permittedModels = saved;
            yield return Kit.Frames(5);
            if (!c.R.Check(ed.Session.Bionic, "a Bionic rolled")) yield break;
            ed.TogglePopover(GravitasToolkit.Features.DupeGeneration.Ui.DupePopoverKind.Stress, (RectTransform)ed.StressSlot.transform, true);
            yield return Kit.Frames(5);
            c.O.Append("  stress choices ").Append(ed.Popover != null ? ed.Popover.Rows.Count : -1).Append('\n');
            if (ed.Popover != null) c.Add(UiRect(ed.Popover.Panel));
            c.Add(UiRect(ed.StressSlot.transform));
            c.MinWidth = 900;
        }

        private static IEnumerator Blueprints(Ctx c)
        {
            SetOption(c, "BlueprintsCreatorName", "Gravitas");   // never the platform user name in a shipped picture
            string temp = Path.Combine(Kit.StateDir, "bpshots");
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            GravitasToolkit.Features.Blueprints.BlueprintLibrary.UseRootForTests(temp);
            c.Undo.Add(() =>
            {
                GravitasToolkit.Features.Blueprints.Ui.BpHost.CloseAll();
                GravitasToolkit.Features.Blueprints.Ui.BpHost.CreateToolbarButton(ToolMenu.Instance);
                GravitasToolkit.Features.Blueprints.BlueprintLibrary.UseRootForTests(null);
            });
            Vector3 pod = Components.Telepads[0].transform.position;
            Vector2I p = Grid.CellToXY(Grid.PosToCell(pod));
            var cap = GravitasToolkit.Features.Blueprints.BlueprintCapture.Capture(0, p.x - 9, p.y - 2, p.x + 9, p.y + 6);
            GravitasToolkit.Features.Blueprints.BlueprintLibrary.CreateFolder(GravitasToolkit.Features.Blueprints.BlueprintLibrary.Root, "Base", out var folder);
            c.R.Check(GravitasToolkit.Features.Blueprints.BlueprintLibrary.Save(folder, "Start room", cap.Blueprint, out _).Ok, "saved Start room");
            GravitasToolkit.Features.Blueprints.Ui.BpHost.Expanded.Add("Base");
            GravitasToolkit.Features.Blueprints.Ui.BpHost.ShowSelector();
            yield return Kit.Frames(5);
            var entry = GravitasToolkit.Features.Blueprints.BlueprintLibrary.Find("Base/Start room" + GravitasToolkit.Features.Blueprints.BlueprintFormat.FileSuffix) as GravitasToolkit.Features.Blueprints.LibraryEntry;
            if (!c.R.Check(entry != null, "entry found")) yield break;
            GravitasToolkit.Features.Blueprints.Ui.BpHost.OpenBlueprint(entry);
            yield return Kit.Frames(10);
            var viewer = GravitasToolkit.Features.Blueprints.Ui.BpHost.Viewer;
            if (!c.R.Check(viewer != null, "viewer open")) yield break;
            c.Add(UiRect(viewer.window));
            c.MinWidth = 0;
        }

        private static IEnumerator PerfMonitor(Ctx c)
        {
            SetOption(c, "PerfMonitor", true);
            yield return Kit.Frames(10);
            Kit.Unpause();
            yield return Kit.RealSeconds(4f);
            var meter = GravitasToolkit.Features.PerfMonitor.PerfMeter.Current;
            if (!c.R.Check(meter != null, "frame rate meter")) { Kit.Pause(); yield break; }
            if (!GravitasToolkit.Features.PerfMonitor.PerfOverlay.ToggleFromMeter()) { c.R.Check(false, "window opened from the meter"); Kit.Pause(); yield break; }
            var overlay = GravitasToolkit.Features.PerfMonitor.PerfOverlay.Current;
            yield return Kit.Frames(3);
            overlay.Window.SetTab(1);
            c.Undo.Add(() => { var o = GravitasToolkit.Features.PerfMonitor.PerfOverlay.Current; if (o != null && o.WindowOpen) o.ToggleWindow(); });
            // Leave it running so the figures fill in; paused again when the scene ends.
            c.Undo.Add(Kit.Pause);
            yield return Kit.RealSeconds(12f);
            // The meter row above the window's top, so the picture shows where the window comes from.
            Rect w = UiRect(overlay.Window.win);
            Rect m = UiRect(meter.transform);
            float top = Mathf.Min(m.y - 4f, w.y);
            c.Add(new Rect(w.x, top, w.width, Mathf.Min(w.y + w.height - top, w.width * 0.5625f)));
            c.MinWidth = 0;
        }

        private static IEnumerator BatchStyles(Ctx c)
        {
            yield return Carve(c);
            var beds = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                GameObject b = Build(c, "Bed", 6 + i * 2, 0);
                if (b != null) beds.Add(b);
            }
            if (!c.R.Check(beds.Count > 1, "beds built")) yield break;
            yield return Kit.Frames(5);
            var owned = Db.GetBuildingFacades().resources.FirstOrDefault(f => f.PrefabID == "Bed" && f.IsUnlocked());
            c.O.Append("  owned bed blueprint ").Append(owned == null ? "none" : owned.Id).Append('\n');
            if (owned != null) beds[0].GetComponent<BuildingFacade>().ApplyBuildingFacade(owned, false);
            yield return Cam(CellPos(c.Cell(10, 1)), 12f);
            yield return SelectAndWait(beds[0]);
            DetailsScreen.Instance.SelectSideScreenTab(DetailsScreen.SidescreenTabTypes.Blueprints);
            yield return Kit.Frames(10);
            var bs = (GravitasToolkit.Features.BatchStyles)Kit.Feature("BatchStyles");
            CosmeticsPanel panel = bs.rows.Keys.FirstOrDefault(k => k != null);
            if (!c.R.Check(panel != null, "Apply to All row")) yield break;
            var row = bs.rows[panel];
            c.O.Append("  row: ").Append(row.allText.text).Append(" / ").Append(row.roomText.text).Append('\n');
            Rect rowRect = UiRect(row.root.transform);
            Rect side = SideScreenRect() ?? rowRect;
            // The beds left of the panel, level with the row.
            yield return PutAtScreenX(CellPos(c.Cell(13, 0)), side.xMin - 100f, rowRect.yMax);
            rowRect = UiRect(row.root.transform);
            side = SideScreenRect() ?? rowRect;
            c.Add(Rect.MinMaxRect(side.xMin, side.yMin, side.xMax, rowRect.yMax + 8f));
            c.Add(CellsRect(c, 6, 0, 13, 1));
            c.AnchorRight = true;
            c.MinWidth = 0;
        }

        // ---------------------------------------------------------------- main menu (start -MainMenu)

        private static readonly HashSet<string> MainMenuScenes = new HashSet<string> { "ClusterSetup", "GeothermalStoryTrait" };

        private static IEnumerator OpenNewColony(Ctx c)
        {
            var S = GravitasToolkit.Features.NewColony.NewColonyFeature.Service;
            if (!c.R.Check(S != null && MainMenu.Instance != null, "New colony available at the main menu")) yield break;
            GravitasToolkit.Features.NewColony.Ui.NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            GravitasToolkit.Features.NewColony.NewColonyFeature.Window.Open(S, S.CreateFromCurrentSettings());
            c.Undo.Add(() => GravitasToolkit.Features.NewColony.Ui.NcWindow.Current?.Close());
            yield return Kit.Frames(20);
        }

        private static IEnumerator ClusterSetup(Ctx c)
        {
            yield return OpenNewColony(c);
            var win = GravitasToolkit.Features.NewColony.Ui.NcWindow.Current;
            if (!c.R.Check(win != null, "New colony window open")) yield break;
            // Moono draws its own "Legally Required!" logo box over the bottom of the screen (outside the game's interface):
            // the picture stops above the window's footer.
            yield return Kit.Frames(3);
            Rect wr = UiRect(win.window);
            c.Add(Rect.MinMaxRect(wr.xMin, wr.yMin, wr.xMax, wr.yMax - wr.height * 0.14f));
            c.Pad = 8f;
            c.MinWidth = 0;
        }

        private static IEnumerator GeothermalStoryTrait(Ctx c)
        {
            yield return OpenNewColony(c);
            var win = GravitasToolkit.Features.NewColony.Ui.NcWindow.Current;
            var S = GravitasToolkit.Features.NewColony.NewColonyFeature.Service;
            if (!c.R.Check(win != null, "New colony window open")) yield break;
            win.StoryButton.Press();
            yield return Kit.Frames(5);
            var story = S.Stories(win.Panels.Draft).FirstOrDefault(s => s.Id.IndexOf("Geothermal", StringComparison.OrdinalIgnoreCase) >= 0);
            c.O.Append("  stories: ").Append(string.Join(", ", S.Stories(win.Panels.Draft).Select(s => s.Id + (s.Unavailable != null ? " (unavailable)" : "")).ToArray())).Append('\n');
            if (!c.R.Check(story != null, "Geothermal Heat Pump in the story traits")) yield break;
            if (!win.Panels.Draft.Stories.Contains(story.Id) && story.Unavailable == null) win.Panels.ToggleStory(story.Id);
            win.Panels.SelectStory(story.Id);
            yield return Kit.Frames(10);
            c.Add(UiRect(win.Modal.window));
            c.MinWidth = 0;
        }

        private static IEnumerator SandboxUnlock(Ctx c)
        {
            bool sandbox = SaveGame.Instance.sandboxEnabled;
            SaveGame.Instance.sandboxEnabled = true;
            c.Undo.Add(() =>
            {
                foreach (KScreen s in new KScreen[] { UnityEngine.Object.FindObjectOfType<GameOptionsScreen>(), UnityEngine.Object.FindObjectOfType<OptionsMenuScreen>() })
                {
                    if (s != null) s.Deactivate();
                }
                if (PauseScreen.Instance != null) PauseScreen.Instance.Show(false);
                SaveGame.Instance.sandboxEnabled = sandbox;
            });
            PauseScreen.Instance.Show(true);
            yield return Kit.Frames(5);
            PauseScreen.Instance.OnOptions();
            yield return Kit.Frames(5);
            OptionsMenuScreen menu = UnityEngine.Object.FindObjectOfType<OptionsMenuScreen>();
            if (!c.R.Check(menu != null, "options menu open")) yield break;
            menu.OnGameOptions();
            yield return Kit.Frames(8);
            GameOptionsScreen game = UnityEngine.Object.FindObjectOfType<GameOptionsScreen>();
            if (!c.R.Check(game != null && game.sandboxButton != null, "game options open")) yield break;
            c.R.Check(game.sandboxButton.isInteractable, "sandbox button usable on an unlocked colony");
            Rect b = UiRect(game.sandboxButton.transform);
            Rect screen = UiRect(game.transform);
            c.O.Append("  button ").Append(R(b)).Append(" screen ").Append(R(screen)).Append('\n');
            // The sandbox section: the button with its label and checkmark, across the window.
            c.Add(Rect.MinMaxRect(screen.xMin + 10f, b.yMin - 150f, b.xMax + 60f, b.yMax + 15f));
            c.MinWidth = 600;
        }

        private static IEnumerator NoManualDelivery(Ctx c)
        {
            if (!c.R.Check(Kit.Feature("NoManualDelivery").Active, "NoManualDelivery on (set it in config.json before the launch)")) { c.Skip = true; yield break; }
            yield return Carve(c);
            GameObject b = Build(c, "Kiln", 6, 0);
            if (b == null) yield break;
            Automatable auto = b.GetComponent<Automatable>();
            if (auto != null) auto.SetAutomationOnly(true);
            yield return Cam(CellPos(c.Cell(6, 2)), 6f);
            yield return SelectAndWait(b);
            yield return Kit.Frames(5);
            yield return SideFrame(c, b, 140f);
        }

        private static IEnumerator RoverRecharge(Ctx c)
        {
            yield return Carve(c);
            GameObject rover = SpawnPrefab("ScoutRover", c.Cell(8, 0));
            if (!c.R.Check(rover != null, "Rover spawned")) yield break;
            SpawnPrefab("Electrobank", c.Cell(3, 0), Grid.SceneLayer.Ore);
            yield return Kit.Frames(10);
            RobotBatteryMonitor.Instance battery = rover.GetSMI<RobotBatteryMonitor.Instance>();
            if (battery != null && battery.amountInstance != null) battery.amountInstance.SetValue(battery.amountInstance.GetMax() * 0.08f);
            // The Rover checks its battery on its own schedule: run until it asks.
            Kit.Unpause();
            yield return Kit.Until(() => Kit.StatusItems(rover).Any(s => s.IndexOf("Power Bank", StringComparison.OrdinalIgnoreCase) >= 0), 15f, new bool[1]);
            Kit.Pause();
            yield return Cam(CellPos(c.Cell(8, 1)), 5f);
            yield return SelectAndWait(rover);
            HideSideScreen(c);
            yield return Kit.Frames(3);
            List<Rect> status = TextRects(DetailsScreen.Instance.gameObject, t => t.IndexOf("Power Bank", StringComparison.OrdinalIgnoreCase) >= 0);
            c.O.Append("  status lines ").Append(status.Count).Append('\n');
            if (!c.R.Check(status.Count > 0, "Awaiting Power Bank shown")) yield break;
            Rect s = status[0];
            Rect det = DetailsRect().Value;
            yield return PutAtScreenX(rover.transform.position, det.xMin - 200f, s.yMax + 120f);
            status = TextRects(DetailsScreen.Instance.gameObject, t => t.IndexOf("Power Bank", StringComparison.OrdinalIgnoreCase) >= 0);
            c.Add(Rect.MinMaxRect(det.xMin, status[0].yMin - 70f, det.xMax, status[0].yMax + 50f));
            Vector3 rp = rover.transform.position;
            c.Add(Grow(WorldRect(rp.x - 1f, rp.y, rp.x, rp.y + 1f), 20f, 20f));
            c.MinWidth = 0;
        }
    }
}
