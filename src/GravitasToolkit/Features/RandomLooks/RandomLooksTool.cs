using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.RandomLooks
{
    /// <summary>
    /// The Randomise Looks drag tool: a FilteredDragTool (the game's filter list; the area box and cursor copied from the
    /// game's Copy Blueprint drag tool, CopyCosmeticsTool, the hover card's styles from its Deconstruct tool) whose filter offers All, Backwall and Buildings. While dragging, the buildings the box
    /// would restyle are planned again whenever the box changes cell; the pieces of joined groups that lie outside the box
    /// are tinted on the tool's overlay plane and counted in the hover card. On release the plan is handed to
    /// <see cref="RandomLooksFeature.Apply"/>. Registered in PlayerController.tools by a prefix on
    /// PlayerController.OnPrefabInit (<see cref="Register"/>); the tool bar button names it by <see cref="ToolName"/>.
    /// </summary>
    internal sealed class RandomLooksTool : FilteredDragTool
    {
        public const string ToolName = "GravitasToolkitRandomLooksTool";

        /// <summary>The tint of pieces outside the box that change with their group (the mock-up's blue).</summary>
        private static readonly Color OutsideTint = new Color(0.35f, 0.65f, 1f, 0.55f);

        private static RandomLooksTool instance;

        /// <summary>The object layers that hold buildings with looks, from the building defs (filled once).</summary>
        private static int[] layers;

        /// <summary>One building, or one joined group of buildings of a type, that gets one new look.</summary>
        internal struct Group
        {
            public BuildingDef Def;
            public string Current;
            public int Start;
            public int Count;
        }

        /// <summary>The plan of the current box: groups, their pieces (flat), counts and the tint of outside pieces.</summary>
        internal readonly List<Group> Groups = new List<Group>();
        internal readonly List<BuildingFacade> Pieces = new List<BuildingFacade>();
        internal int InsideCount;
        internal int OutsideCount;

        /// <summary>The hover card's lines for the current box, made when the box changes cell.</summary>
        internal string CountLine;
        internal string OutsideLine;

        private readonly HashSet<GameObject> visited = new HashSet<GameObject>();
        private readonly List<GameObject> stack = new List<GameObject>();
        private readonly HashSet<ToolMenu.CellColorData> tint = new HashSet<ToolMenu.CellColorData>();

        /// <summary>Usable looks per building type, read once per drag (what the Blueprint tab's picker offers).</summary>
        private readonly Dictionary<BuildingDef, List<string>> looks = new Dictionary<BuildingDef, List<string>>();

        private int lastX0 = int.MinValue;
        private int lastY0;
        private int lastX1;
        private int lastY1;

        public static RandomLooksTool Instance
        {
            get
            {
                if (instance == null && PlayerController.Instance != null && PlayerController.Instance.tools != null)
                {
                    foreach (InterfaceTool tool in PlayerController.Instance.tools)
                    {
                        if (tool is RandomLooksTool found)
                        {
                            instance = found;
                            break;
                        }
                    }
                }
                return instance;
            }
        }

        public static bool IsActiveTool => instance != null && PlayerController.Instance != null && PlayerController.Instance.ActiveTool == instance;

        /// <summary>Adds the tool's prototype to the tool list before PlayerController instantiates them.</summary>
        public static void Register(PlayerController controller)
        {
            if (controller == null || controller.tools == null)
            {
                return;
            }
            DragTool source = null;
            HoverTextConfiguration sourceHover = null;
            foreach (InterfaceTool tool in controller.tools)
            {
                if (tool != null && tool.name == ToolName)
                {
                    return;
                }
                if (tool is DragTool drag && drag.areaVisualizer != null && (source == null || tool is CopyCosmeticsTool))
                {
                    source = drag;
                }
                if (tool is DeconstructTool)
                {
                    sourceHover = tool.GetComponent<HoverTextConfiguration>();
                }
            }
            if (source == null)
            {
                Log.Warn("RandomLooks: no drag tool to copy the box from; the tool is not available");
                return;
            }
            GameObject prototype = new GameObject(ToolName);
            prototype.SetActive(false);
            prototype.transform.SetParent(controller.transform, false);
            RandomLooksTool tool2 = prototype.AddComponent<RandomLooksTool>();
            tool2.areaVisualizer = source.areaVisualizer;
            tool2.areaVisualizerTextPrefab = source.areaVisualizerTextPrefab;
            tool2.areaColour = source.areaColour;
            tool2.boxCursor = source.boxCursor;
            tool2.cursor = source.cursor;
            tool2.cursorOffset = source.cursorOffset;
            tool2.visualizer = source.visualizer;
            tool2.visualizerLayer = source.visualizerLayer;
            if (sourceHover == null)
            {
                sourceHover = source.GetComponent<HoverTextConfiguration>();
            }
            RandomLooksHover hover = prototype.AddComponent<RandomLooksHover>();
            if (sourceHover != null)
            {
                hover.HoverTextStyleSettings = sourceHover.HoverTextStyleSettings;
                hover.ToolTitleTextStyle = sourceHover.ToolTitleTextStyle;
                hover.Styles_Title = sourceHover.Styles_Title;
                hover.Styles_BodyText = sourceHover.Styles_BodyText;
                hover.Styles_Instruction = sourceHover.Styles_Instruction;
                hover.Styles_Warning = sourceHover.Styles_Warning;
                hover.Styles_Values = sourceHover.Styles_Values;
            }
            List<InterfaceTool> tools = new List<InterfaceTool>(controller.tools) { tool2 };
            controller.tools = tools.ToArray();
        }

        public static void Forget()
        {
            instance = null;
        }

        // ---- Filter ---------------------------------------------------------------------------------

        protected override void GetDefaultFilters(out ToolParameterMenu.ToggleData[] filters)
        {
            filters = new[]
            {
                new ToolParameterMenu.ToggleData(ToolParameterMenu.FILTERLAYERS.ALL, ToolParameterMenu.ToggleState.On),
                new ToolParameterMenu.ToggleData(ToolParameterMenu.FILTERLAYERS.BACKWALL, ToolParameterMenu.ToggleState.Off),
                new ToolParameterMenu.ToggleData(ToolParameterMenu.FILTERLAYERS.BUILDINGS, ToolParameterMenu.ToggleState.Off),
            };
        }

        /// <summary>The game narrows a filtered tool to the overlay's layer (Power: Wires), which this filter does not
        /// have; the filter stays the player's choice in every overlay.</summary>
        protected override void OnOverlayChanged(HashedString overlay)
        {
            if (IsActive && ToolMenu.Instance != null && ToolMenu.Instance.toolParameterMenu != null)
            {
                ToolMenu.Instance.toolParameterMenu.PopulateMenu(currentFilters);
                RandomLooksFeature.RefreshUndoButton();
            }
        }

        private bool FilterOn(string name)
        {
            foreach (ToolParameterMenu.ToggleData filter in currentFilters)
            {
                if (filter.name == name)
                {
                    return filter.IsOn;
                }
            }
            return false;
        }

        /// <summary>All: everything. Backwall: drywall and the like. Buildings: everything but backwall, wires and automation.</summary>
        private bool Passes(BuildingDef def)
        {
            if (FilterOn(ToolParameterMenu.FILTERLAYERS.ALL))
            {
                return true;
            }
            string layer = GetFilterLayerFromObjectLayer(def.ObjectLayer);
            if (layer == "BackWall")
            {
                return FilterOn(ToolParameterMenu.FILTERLAYERS.BACKWALL);
            }
            if (layer == "Wires" || layer == "Logic")
            {
                return false;
            }
            return FilterOn(ToolParameterMenu.FILTERLAYERS.BUILDINGS);
        }

        // ---- Drag -----------------------------------------------------------------------------------

        public override void OnLeftClickDown(Vector3 cursor_pos)
        {
            looks.Clear();
            ClearPlan();
            base.OnLeftClickDown(cursor_pos);
        }

        public override void OnMouseMove(Vector3 cursorPos)
        {
            base.OnMouseMove(cursorPos);
            if (!Dragging || !RandomLooksFeature.IsActive)
            {
                return;
            }
            try
            {
                Box(downPos, cursorPos, out int x0, out int y0, out int x1, out int y1);
                if (x0 == lastX0 && y0 == lastY0 && x1 == lastX1 && y1 == lastY1)
                {
                    return;
                }
                lastX0 = x0;
                lastY0 = y0;
                lastX1 = x1;
                lastY1 = y1;
                Plan(x0, y0, x1, y1, true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RandomLooks.Preview", e);
                ClearPlan();
            }
        }

        /// <summary>DragTool.OnDragComplete is protected in the game and cannot be overridden against the publicized
        /// reference, so the drag's end is taken from the public OnLeftClickUp, as the Blueprints capture tool does.</summary>
        public override void OnLeftClickUp(Vector3 cursor_pos)
        {
            bool wasDragging = Dragging;
            Vector3 cursorDown = downPos;
            base.OnLeftClickUp(cursor_pos);
            if (!wasDragging || !RandomLooksFeature.IsActive)
            {
                ClearPlan();
                return;
            }
            try
            {
                Box(cursorDown, cursor_pos, out int x0, out int y0, out int x1, out int y1);
                Plan(x0, y0, x1, y1, false);
                Vector3 centre = Grid.CellToPosCCC(Grid.XYToCell((x0 + x1) / 2, (y0 + y1) / 2), Grid.SceneLayer.FXFront);
                RandomLooksFeature.Apply(this, centre);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RandomLooks.Drag", e);
            }
            ClearPlan();
        }

        public override void GetOverlayColorData(out HashSet<ToolMenu.CellColorData> colors)
        {
            colors = Dragging && tint.Count > 0 ? tint : null;
        }

        private void ClearPlan()
        {
            Groups.Clear();
            Pieces.Clear();
            visited.Clear();
            tint.Clear();
            InsideCount = 0;
            OutsideCount = 0;
            CountLine = null;
            OutsideLine = null;
            lastX0 = int.MinValue;
        }

        /// <summary>The box in cells, both corners clamped to the asteroid on screen as DragTool draws it.</summary>
        private void Box(Vector3 down, Vector3 up, out int x0, out int y0, out int x1, out int y1)
        {
            WorldContainer world = ClusterManager.Instance.activeWorld;
            Grid.PosToXY(ClampPositionToWorld(down, world), out int ax, out int ay);
            Grid.PosToXY(ClampPositionToWorld(up, world), out int bx, out int by);
            x0 = Math.Min(ax, bx);
            x1 = Math.Max(ax, bx);
            y0 = Math.Min(ay, by);
            y1 = Math.Max(ay, by);
        }

        // ---- Planning -------------------------------------------------------------------------------

        /// <summary>
        /// Every finished building in the box whose type offers another usable look and that the filter lets
        /// through, each joined group whole (also past the box) while joined pieces share a look. <paramref name="preview"/>: the outside pieces' cells
        /// are tinted.
        /// </summary>
        private void Plan(int x0, int y0, int x1, int y1, bool preview)
        {
            ClearPlan();
            lastX0 = x0;
            lastY0 = y0;
            lastX1 = x1;
            lastY1 = y1;
            int worldId = ClusterManager.Instance.activeWorldId;
            int[] scanLayers = Layers();
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != worldId)
                    {
                        continue;
                    }
                    foreach (int layer in scanLayers)
                    {
                        GameObject go = Grid.Objects[cell, layer];
                        if (go == null || !visited.Add(go) || !Candidate(go, out BuildingFacade facade, out BuildingDef def) || !Passes(def))
                        {
                            continue;
                        }
                        int start = Pieces.Count;
                        Pieces.Add(facade);
                        if (Options.Instance.RandomLooksConnected
                            && (go.TryGetComponent(out AnimTileable _) || go.TryGetComponent(out KAnimGraphTileVisualizer _)))
                        {
                            Flood(go, def);
                        }
                        Groups.Add(new Group { Def = def, Current = BatchStyles.Normalize(facade.CurrentFacade), Start = start, Count = Pieces.Count - start });
                    }
                }
            }
            for (int i = 0; i < Pieces.Count; i++)
            {
                Building building = Pieces[i].GetComponent<Building>();
                if (Inside(building, x0, y0, x1, y1))
                {
                    InsideCount++;
                    continue;
                }
                OutsideCount++;
                if (preview)
                {
                    foreach (int cell in building.PlacementCells)
                    {
                        tint.Add(new ToolMenu.CellColorData(cell, OutsideTint));
                    }
                }
            }
            if (preview)
            {
                CountLine = string.Format(RandomLooksFeature.HoverCount, InsideCount);
                OutsideLine = OutsideCount > 0 ? string.Format(RandomLooksFeature.HoverOutside, OutsideCount) : null;
            }
        }

        private static bool Inside(Building building, int x0, int y0, int x1, int y1)
        {
            foreach (int cell in building.PlacementCells)
            {
                Grid.CellToXY(cell, out int x, out int y);
                if (x >= x0 && x <= x1 && y >= y0 && y <= y1)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A finished building whose type offers two or more looks, or, with the default look left out, one it does not show.</summary>
        private bool Candidate(GameObject go, out BuildingFacade facade, out BuildingDef def)
        {
            facade = null;
            def = null;
            if (!go.TryGetComponent(out BuildingComplete complete) || complete.Def == null || !go.TryGetComponent(out facade))
            {
                return false;
            }
            def = complete.Def;
            List<string> usable = Looks(def);
            return usable.Count >= 2 || (usable.Count == 1 && !Options.Instance.RandomLooksDefaultLook
                && usable[0] != BatchStyles.Normalize(facade.CurrentFacade));
        }

        /// <summary>
        /// The pieces joined to <paramref name="seed"/>, as the game joins them: AnimTileable hides an edge when the
        /// object on its layer in the next cell carries one of its tags (drywall, mouldings, farm tiles); wires join
        /// through their utility connections (KAnimGraphTileVisualizer). Only finished pieces of the same type.
        /// </summary>
        private void Flood(GameObject seed, BuildingDef def)
        {
            stack.Clear();
            stack.Add(seed);
            while (stack.Count > 0)
            {
                GameObject go = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                if (go.TryGetComponent(out AnimTileable tileable))
                {
                    int cell = Grid.PosToCell(go);
                    Grid.CellToXY(cell, out int x, out int y);
                    Extents e = tileable.extents;
                    go.TryGetComponent(out Rotatable rotatable);
                    Visit(cell, new CellOffset(e.x - x - 1, 0), rotatable, tileable, def);
                    Visit(cell, new CellOffset(e.x - x + e.width, 0), rotatable, tileable, def);
                    Visit(cell, new CellOffset(0, e.y - y + e.height), rotatable, tileable, def);
                    Visit(cell, new CellOffset(0, e.y - y - 1), rotatable, tileable, def);
                }
                else if (go.TryGetComponent(out KAnimGraphTileVisualizer graph))
                {
                    UtilityConnections connections = graph.Connections;
                    Join(graph, connections, UtilityConnections.Left, Direction.Left, def);
                    Join(graph, connections, UtilityConnections.Right, Direction.Right, def);
                    Join(graph, connections, UtilityConnections.Up, Direction.Up, def);
                    Join(graph, connections, UtilityConnections.Down, Direction.Down, def);
                }
            }
        }

        private void Visit(int cell, CellOffset offset, Rotatable rotatable, AnimTileable tileable, BuildingDef def)
        {
            if (rotatable != null)
            {
                offset = rotatable.GetRotatedCellOffset(offset);
            }
            int next = Grid.OffsetCell(cell, offset);
            if (!Grid.IsValidCell(next))
            {
                return;
            }
            GameObject other = Grid.Objects[next, (int)tileable.objectLayer];
            if (other != null && other.TryGetComponent(out KPrefabID id) && id.HasAnyTags(tileable.tags))
            {
                Add(other, def);
            }
        }

        private void Join(KAnimGraphTileVisualizer graph, UtilityConnections connections, UtilityConnections flag, Direction direction, BuildingDef def)
        {
            if ((connections & flag) == 0)
            {
                return;
            }
            KAnimGraphTileVisualizer other = graph.GetNeighbour(direction);
            if (other != null)
            {
                Add(other.gameObject, def);
            }
        }

        private void Add(GameObject go, BuildingDef def)
        {
            if (visited.Contains(go) || !go.TryGetComponent(out BuildingComplete complete) || complete.Def != def
                || !go.TryGetComponent(out BuildingFacade facade))
            {
                return;
            }
            visited.Add(go);
            Pieces.Add(facade);
            stack.Add(go);
        }

        // ---- Looks ----------------------------------------------------------------------------------

        /// <summary>The default look (unless left out) and every look of the type the player can use, as the Blueprint tab offers them
        /// (FacadeSelectionPanel: PermitResource.IsUnlocked; looks of DLCs the player lacks are not in the database).</summary>
        internal List<string> Looks(BuildingDef def)
        {
            if (looks.TryGetValue(def, out List<string> list))
            {
                return list;
            }
            list = new List<string>();
            if (Options.Instance.RandomLooksDefaultLook)
            {
                list.Add(BatchStyles.DefaultFacadeId);
            }
            if (def.AvailableFacades != null)
            {
                foreach (string id in def.AvailableFacades)
                {
                    if (BatchStyles.IsUsable(id) && !list.Contains(id))
                    {
                        list.Add(id);
                    }
                }
            }
            looks[def] = list;
            return list;
        }

        private static int[] Layers()
        {
            if (layers != null)
            {
                return layers;
            }
            List<int> found = new List<int>();
            foreach (BuildingDef def in Assets.BuildingDefs)
            {
                if (def != null && def.AvailableFacades != null && def.AvailableFacades.Count > 0 && !found.Contains((int)def.ObjectLayer))
                {
                    found.Add((int)def.ObjectLayer);
                }
            }
            layers = found.ToArray();
            return layers;
        }
    }

    /// <summary>The tool's hover card: title, what the box restyles (and how many joined pieces outside it), the mouse hints.</summary>
    internal sealed class RandomLooksHover : HoverTextConfiguration
    {
        private string titleSource;
        private string title;

        public override void UpdateHoverElements(List<KSelectable> hover_objects)
        {
            HoverTextScreen screen = HoverTextScreen.Instance;
            if (screen == null)
            {
                return;
            }
            string name = RandomLooksFeature.ToolNameText;
            if (!ReferenceEquals(name, titleSource))
            {
                titleSource = name;
                title = name.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
            }
            ActionName = STRINGS.UI.TOOLS.DECONSTRUCT.TOOLACTION;
            HoverTextDrawer drawer = screen.BeginDrawing();
            drawer.BeginShadowBar();
            drawer.DrawText(title, ToolTitleTextStyle);
            RandomLooksTool tool = RandomLooksTool.Instance;
            if (tool != null && tool.Dragging && tool.CountLine != null)
            {
                drawer.NewLine();
                drawer.DrawText(tool.CountLine, Styles_BodyText.Standard);
                if (tool.OutsideLine != null)
                {
                    drawer.NewLine();
                    drawer.DrawText(tool.OutsideLine, Styles_BodyText.Standard);
                }
            }
            DrawInstructions(screen, drawer);
            drawer.EndShadowBar();
            drawer.EndDrawing();
        }
    }
}
