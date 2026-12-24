using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>What our drag-a-box tools share: a prototype made from one of the game's drag tools, and finding the live tool.</summary>
    internal static class BpBoxTools
    {
        /// <summary>Adds a prototype to the tool list before PlayerController makes the live tools from it, with the box, area
        /// text, cursor and hover styles of a vanilla drag tool.</summary>
        public static void Register<TTool, THover>(PlayerController controller, string name, string title, string action)
            where TTool : DragTool
            where THover : HoverTextConfiguration
        {
            if (controller == null || controller.tools == null)
            {
                return;
            }
            DragTool source = null;
            foreach (InterfaceTool tool in controller.tools)
            {
                if (tool != null && tool.name == name)
                {
                    return;
                }
                if (tool is DragTool drag && drag.areaVisualizer != null
                    && (source == null || (!IsPlainBox(source) && IsPlainBox(drag))))
                {
                    source = drag;
                }
            }
            if (source == null)
            {
                Log.Warn("Blueprints: no drag tool to copy the box from; " + name + " is not available");
                return;
            }
            GameObject prototype = new GameObject(name);
            prototype.SetActive(false);
            prototype.transform.SetParent(controller.transform, false);
            TTool made = prototype.AddComponent<TTool>();
            made.areaVisualizer = source.areaVisualizer;
            made.areaVisualizerTextPrefab = source.areaVisualizerTextPrefab;
            made.areaColour = source.areaColour;
            made.boxCursor = source.boxCursor;
            made.cursor = source.cursor;
            made.cursorOffset = source.cursorOffset;
            made.visualizer = source.visualizer;
            made.visualizerLayer = source.visualizerLayer;
            HoverTextConfiguration sourceHover = source.GetComponent<HoverTextConfiguration>();
            THover hover = prototype.AddComponent<THover>();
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
            hover.ToolName = title;
            hover.ActionName = action;
            controller.tools = new List<InterfaceTool>(controller.tools) { made }.ToArray();
        }

        private static bool IsPlainBox(DragTool tool) => tool.name == "CancelTool" || tool.name == "DeconstructTool" || tool.name == "DigTool";

        /// <summary>The live tool (the clone PlayerController made), or null.</summary>
        public static TTool Find<TTool>()
            where TTool : InterfaceTool
        {
            if (PlayerController.Instance != null && PlayerController.Instance.tools != null)
            {
                foreach (InterfaceTool tool in PlayerController.Instance.tools)
                {
                    if (tool is TTool found)
                    {
                        return found;
                    }
                }
            }
            return null;
        }
    }
}
