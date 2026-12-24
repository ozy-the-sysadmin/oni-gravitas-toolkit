using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    internal enum BpRoomToolMode
    {
        Move,
        Remove,
    }

    /// <summary>
    /// The edit room's box tool: takes every part the box touches, in the chosen layers, and removes it or hangs it on the
    /// cursor to be put down elsewhere (<see cref="BlueprintPlacer"/>).
    /// </summary>
    internal sealed class BpRoomTool : DragTool
    {
        private const string ToolName = "GravitasToolkitBlueprintRoomTool";

        private static BpRoomTool instance;

        public static BpRoomTool Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = BpBoxTools.Find<BpRoomTool>();
                }
                return instance;
            }
        }

        public static BpRoomToolMode Does { get; private set; }

        /// <summary>The layers Move and Remove take.</summary>
        public static byte Layers { get; private set; } = BlueprintLayers.All;

        public static bool IsActive => Instance != null && PlayerController.Instance != null && PlayerController.Instance.ActiveTool == Instance;

        private int lastCell = Grid.InvalidCell;

        /// <summary>What the box holds, for the hover card; null when nothing is dragged.</summary>
        public string CountLine;

        /// <summary>The last box was empty.</summary>
        public bool Nothing;

        public static void Register(PlayerController controller)
        {
            BpBoxTools.Register<BpRoomTool, BpRoomHover>(controller, ToolName, PlacementText.MoveTitle, T.RoomDrag);
        }

        public static void Forget()
        {
            instance = null;
            Layers = BlueprintLayers.All;
        }

        public static Sprite Icon(BpRoomToolMode mode)
        {
            return mode == BpRoomToolMode.Move ? UiArt.Named("action_move_to_storage|icon_action_moveto|icon_move_to_storage", BpGlyphs.Swap)
                : UiArt.Named("icon_action_deconstruct", UiGlyphs.Close);
        }

        public static void Activate(BpRoomToolMode mode)
        {
            BpRoomTool tool = Instance;
            if (tool == null)
            {
                return;
            }
            Does = mode;
            ToolMenu.Instance?.ClearSelection();
            tool.CountLine = null;
            tool.Nothing = false;
            BpToolMarker.Apply(tool.visualizer, Icon(mode));
            if (tool.TryGetComponent(out BpRoomHover hover))
            {
                hover.ToolName = mode == BpRoomToolMode.Move ? PlacementText.MoveTitle : T.RoomRemoveTitle;
            }
            PlayerController.Instance.ActivateTool(tool);
            BpRoomBar.Refresh();
        }

        /// <summary>After parts were put down: ready for the next ones.</summary>
        public static void Reactivate()
        {
            Activate(Does);
        }

        /// <summary>A click on a layer: alone at first, then added or taken away; none left means all.</summary>
        public static void ToggleLayer(BlueprintLayer layer)
        {
            byte bit = BlueprintLayers.Bit(layer);
            Layers = Layers == BlueprintLayers.All ? bit : (byte)(Layers ^ bit);
            if (Layers == 0)
            {
                Layers = BlueprintLayers.All;
            }
        }

        public static void AllLayers()
        {
            Layers = BlueprintLayers.All;
        }

        /// <summary>An overlay picks its layer, as it does for the game's own Deconstruct.</summary>
        public static void LayersFor(HashedString overlay)
        {
            BlueprintLayer? layer = overlay == OverlayModes.Power.ID ? BlueprintLayer.PowerWires
                : overlay == OverlayModes.LiquidConduits.ID ? BlueprintLayer.LiquidPipes
                : overlay == OverlayModes.GasConduits.ID ? BlueprintLayer.GasPipes
                : overlay == OverlayModes.SolidConveyor.ID ? BlueprintLayer.ConveyorRails
                : overlay == OverlayModes.Logic.ID ? BlueprintLayer.Automation
                : (BlueprintLayer?)null;
            Layers = layer.HasValue ? BlueprintLayers.Bit(layer.Value) : BlueprintLayers.All;
        }

        public override void OnMouseMove(Vector3 cursorPos)
        {
            base.OnMouseMove(cursorPos);
            if (!Dragging || !BpEditRoom.Ready)
            {
                return;
            }
            int cell = Grid.PosToCell(cursorPos);
            if (cell == lastCell)
            {
                return;
            }
            lastCell = cell;
            Nothing = false;
            try
            {
                CountLine = string.Format(T.RoomPartsFormat, Boxed(downPos, cursorPos).Count);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Room.Box", e);
            }
        }

        private static HashSet<int> Boxed(Vector3 from, Vector3 to)
        {
            BpCaptureTool.Box(from, to, out int x0, out int y0, out int x1, out int y1, out bool _);
            return BpEditRoom.Current.PartsIn(x0, y0, x1, y1, Layers);
        }

        // DragTool.OnDragComplete cannot be overridden against the publicized reference (CS0507).
        public override void OnLeftClickUp(Vector3 cursorPos)
        {
            bool wasDragging = Dragging;
            Vector3 from = downPos;
            base.OnLeftClickUp(cursorPos);
            CountLine = null;
            lastCell = Grid.InvalidCell;
            if (!wasDragging || !BpEditRoom.Ready || BpEditRoom.Current.Working)
            {
                return;
            }
            BpHost.Guard("RoomTool", () =>
            {
                Vector3 to = ClampPositionToWorld(cursorPos, ClusterManager.Instance.activeWorld);
                HashSet<int> parts = Boxed(from, to);
                Nothing = parts.Count == 0;
                if (Does == BpRoomToolMode.Remove)
                {
                    BpEditRoom.Current.Remove(parts);
                }
                else
                {
                    BpEditRoom.Current.Lift(parts, Grid.PosToCell(to));
                }
            });
        }
    }

    internal sealed class BpRoomHover : HoverTextConfiguration
    {
        public override void UpdateHoverElements(List<KSelectable> hoverObjects)
        {
            HoverTextScreen screen = HoverTextScreen.Instance;
            BpRoomTool tool = BpRoomTool.Instance;
            if (screen == null || tool == null)
            {
                return;
            }
            HoverTextDrawer drawer = screen.BeginDrawing();
            drawer.BeginShadowBar();
            DrawTitle(screen, drawer);
            if (tool.CountLine != null || tool.Nothing)
            {
                drawer.NewLine();
                drawer.DrawText(tool.CountLine ?? T.RoomNothing, tool.CountLine != null ? Styles_BodyText.Standard : Styles_Warning.Standard);
            }
            DrawInstructions(screen, drawer);
            drawer.EndShadowBar();
            drawer.EndDrawing();
        }
    }
}
