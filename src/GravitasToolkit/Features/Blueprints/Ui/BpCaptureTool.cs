using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The capture tool: a box DragTool (the game's own box visualizer, area text and cursor, copied from a vanilla drag
    /// tool's prefab; the marker on the cell is <see cref="BpCaptureMarker"/>'s) with a hover card counting what the box holds. The cheap <see cref="BlueprintCapture.Preview"/>
    /// runs only when the dragged box changes cell; the card only redraws cached strings. On release the box is
    /// captured; an empty box says so in the hover card and the tool stays; otherwise the Save prompt opens.
    /// Registered in PlayerController.tools by a prefix on PlayerController.OnPrefabInit (<see cref="Register"/>).
    /// </summary>
    internal sealed class BpCaptureTool : DragTool
    {
        public const string ToolName = "GravitasToolkitBlueprintCaptureTool";

        private static BpCaptureTool instance;

        /// <summary>The live tool (the clone PlayerController made), found in its tool list once per colony.</summary>
        public static BpCaptureTool Instance
        {
            get
            {
                if (instance == null && PlayerController.Instance != null && PlayerController.Instance.tools != null)
                {
                    foreach (InterfaceTool tool in PlayerController.Instance.tools)
                    {
                        if (tool is BpCaptureTool capture)
                        {
                            instance = capture;
                            break;
                        }
                    }
                }
                return instance;
            }
        }

        public static bool IsActive => Instance != null && PlayerController.Instance != null && PlayerController.Instance.ActiveTool == Instance;

        private int lastX0 = int.MinValue;
        private int lastY0;
        private int lastX1;
        private int lastY1;
        private int lastCellUnderCursor = -1;

        /// <summary>Lines of the hover card, rebuilt on cell change only.</summary>
        public string SizeLine;
        public string CutLine;
        public string ClampLine;

        /// <summary>The last drag's outcome when it saved nothing (shown in the card until the next drag), or null.</summary>
        public string NoticeLine;
        public string NoticeHint;

        /// <summary>Adds the tool's prototype to the tool list before PlayerController instantiates them.</summary>
        public static void Register(PlayerController controller)
        {
            if (controller == null || controller.tools == null)
            {
                return;
            }
            foreach (InterfaceTool existing in controller.tools)
            {
                if (existing != null && existing.name == ToolName)
                {
                    return;
                }
            }
            DragTool source = null;
            foreach (InterfaceTool tool in controller.tools)
            {
                if (tool is DragTool drag && drag.areaVisualizer != null && (tool.name == "CancelTool" || tool.name == "DeconstructTool" || tool.name == "DigTool"))
                {
                    source = drag;
                    break;
                }
            }
            if (source == null)
            {
                foreach (InterfaceTool tool in controller.tools)
                {
                    if (tool is DragTool drag && drag.areaVisualizer != null)
                    {
                        source = drag;
                        break;
                    }
                }
            }
            if (source == null)
            {
                Log.Warn("Blueprints: no drag tool to copy the box from; capture is not available");
                return;
            }
            GameObject prototype = new GameObject(ToolName);
            prototype.SetActive(false);
            prototype.transform.SetParent(controller.transform, false);
            BpCaptureTool capture = prototype.AddComponent<BpCaptureTool>();
            capture.areaVisualizer = source.areaVisualizer;
            capture.areaVisualizerTextPrefab = source.areaVisualizerTextPrefab;
            capture.areaColour = source.areaColour;
            capture.boxCursor = source.boxCursor;
            capture.cursor = source.cursor;
            capture.cursorOffset = source.cursorOffset;
            capture.visualizer = source.visualizer;
            capture.visualizerLayer = source.visualizerLayer;
            HoverTextConfiguration sourceHover = source.GetComponent<HoverTextConfiguration>();
            BpCaptureHover hover = prototype.AddComponent<BpCaptureHover>();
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
            hover.ToolName = T.CaptureToolTitle;
            hover.ActionName = T.CaptureToolAction;
            List<InterfaceTool> tools = new List<InterfaceTool>(controller.tools) { capture };
            controller.tools = tools.ToArray();
        }

        public static void Forget()
        {
            instance = null;
        }

        public static bool Activate()
        {
            if (Instance == null || PlayerController.Instance == null)
            {
                return false;
            }
            ToolMenu.Instance?.ClearSelection();
            Instance.NoticeLine = null;
            Instance.NoticeHint = null;
            BpCaptureMarker.Apply(Instance.visualizer);
            PlayerController.Instance.ActivateTool(Instance);
            return true;
        }

        private void ResetCard()
        {
            lastX0 = int.MinValue;
            lastCellUnderCursor = -1;
            SizeLine = null;
            CutLine = null;
            ClampLine = null;
        }

        public override void OnMouseMove(Vector3 cursorPos)
        {
            base.OnMouseMove(cursorPos);
            if (!Dragging || !BlueprintsFeature.IsActive)
            {
                return;
            }
            NoticeLine = null;
            NoticeHint = null;
            int cell = Grid.PosToCell(cursorPos);
            if (cell == lastCellUnderCursor)
            {
                return;
            }
            lastCellUnderCursor = cell;
            try
            {
                Box(downPos, cursorPos, out int x0, out int y0, out int x1, out int y1, out bool clamped);
                if (x0 == lastX0 && y0 == lastY0 && x1 == lastX1 && y1 == lastY1)
                {
                    return;
                }
                lastX0 = x0;
                lastY0 = y0;
                lastX1 = x1;
                lastY1 = y1;
                CaptureResult preview = BlueprintCapture.Preview(ClusterManager.Instance.activeWorldId, x0, y0, x1, y1);
                SizeLine = string.Format(T.CaptureSizeFormat, Math.Abs(preview.X1 - preview.X0) + 1, Math.Abs(preview.Y1 - preview.Y0) + 1, preview.PartCount);
                CutLine = preview.CutByEdge > 0 ? string.Format(T.CaptureCutFormat, preview.CutByEdge) : null;
                ClampLine = clamped ? (string)T.CaptureClamped : null;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.CapturePreview", e);
            }
        }

        private static void Box(Vector3 down, Vector3 up, out int x0, out int y0, out int x1, out int y1, out bool clamped)
        {
            Grid.PosToXY(down, out x0, out y0);
            Grid.PosToXY(up, out x1, out y1);
            int ox0 = x0, oy0 = y0, ox1 = x1, oy1 = y1;
            BlueprintCapture.ClampRect(ClusterManager.Instance.activeWorldId, ref x0, ref y0, ref x1, ref y1);
            clamped = ox0 != x0 || oy0 != y0 || ox1 != x1 || oy1 != y1;
        }

        /// <summary>The drag ends: the box (clamped to the world as DragTool does) is captured. DragTool.OnDragComplete is
        /// protected in the game and cannot be overridden against the publicized reference (CS0507), so this hooks the
        /// public OnLeftClickUp instead.</summary>
        public override void OnLeftClickUp(Vector3 cursor_pos)
        {
            bool wasDragging = Dragging;
            Vector3 cursorDown = downPos;
            base.OnLeftClickUp(cursor_pos);
            if (!wasDragging || !BlueprintsFeature.IsActive)
            {
                return;
            }
            Vector3 cursorUp = ClampPositionToWorld(cursor_pos, ClusterManager.Instance.activeWorld);
            try
            {
                Box(cursorDown, cursorUp, out int x0, out int y0, out int x1, out int y1, out bool _);
                CaptureResult result = BlueprintCapture.Capture(ClusterManager.Instance.activeWorldId, x0, y0, x1, y1);
                ResetCard();
                if (result == null || result.Empty || result.Blueprint == null)
                {
                    // Said in the tool's own hover card until the next drag (no floating notice).
                    NoticeLine = T.CaptureNothing;
                    NoticeHint = T.CaptureNothingHint;
                    return;
                }
                SelectTool.Instance?.Activate();
                BpHost.CaptureFinished(result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.Capture", e);
                NoticeLine = T.CaptureFailed;
                NoticeHint = null;
            }
        }
    }

    /// <summary>The capture tool's hover card: title, size and parts, cut-by-edge warning, and the mouse hints.</summary>
    internal sealed class BpCaptureHover : HoverTextConfiguration
    {
        public override void UpdateHoverElements(List<KSelectable> hover_objects)
        {
            HoverTextScreen screen = HoverTextScreen.Instance;
            if (screen == null)
            {
                return;
            }
            HoverTextDrawer drawer = screen.BeginDrawing();
            drawer.BeginShadowBar();
            DrawTitle(screen, drawer);
            BpCaptureTool tool = BpCaptureTool.Instance;
            string size = tool != null && tool.Dragging ? tool.SizeLine : null;
            drawer.NewLine();
            if (size == null && tool != null && tool.NoticeLine != null)
            {
                // The last drag saved nothing: say so in the card itself, in place of the idle hint.
                drawer.DrawText(tool.NoticeLine, Styles_Warning.Standard);
                if (tool.NoticeHint != null)
                {
                    drawer.NewLine();
                    drawer.DrawText(tool.NoticeHint, Styles_BodyText.Standard);
                }
            }
            else
            {
                drawer.DrawText(size ?? T.CaptureIdle, Styles_BodyText.Standard);
            }
            if (size != null && tool.CutLine != null)
            {
                drawer.NewLine();
                drawer.DrawText(tool.CutLine, Styles_Warning.Standard);
            }
            if (size != null && tool.ClampLine != null)
            {
                drawer.NewLine();
                drawer.DrawText(tool.ClampLine, Styles_Warning.Standard);
            }
            DrawInstructions(screen, drawer);
            drawer.EndShadowBar();
            drawer.EndDrawing();
        }
    }
}
