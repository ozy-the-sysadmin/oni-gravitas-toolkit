using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The placement tool: an InterfaceTool added to PlayerController.tools the first time a placement starts in a
    /// colony (no patch needed). It only forwards input to <see cref="BlueprintPlacer"/>: cursor cell changes, the
    /// click, the game's rotate key (mirror), the priority number keys and Ctrl+Z. Escape and right-click are the
    /// game's own (ToolMenu sends them to SelectTool for any non-default tool), and leaving the tool is seen by
    /// the PlayerController.DeactivateTool prefix. Only public virtuals are overridden: the publicized protected
    /// ones (OnActivateTool, OnDeactivateTool) would change accessibility at run time.
    /// </summary>
    internal sealed class BlueprintPlaceTool : InterfaceTool
    {
        public static BlueprintPlaceTool Instance;

        private int lastCell = Grid.InvalidCell;

        /// <summary>Creates the tool next to the game's own tools, copying the build tool's cursor and hover styles.</summary>
        public static BlueprintPlaceTool Create(PlayerController controller)
        {
            GameObject go = new GameObject("GravitasToolkitBlueprintPlaceTool");
            go.SetActive(false);
            go.transform.SetParent(controller.transform, false);
            BlueprintPlaceHoverCard card = go.AddComponent<BlueprintPlaceHoverCard>();
            card.ToolName = PlacementText.ToolTitle;
            card.ActionName = PlacementText.ActionPlace;
            BlueprintPlaceTool tool = go.AddComponent<BlueprintPlaceTool>();
            InterfaceTool source = null;
            foreach (InterfaceTool t in controller.tools)
            {
                if (t is BuildTool)
                {
                    source = t;
                    break;
                }
                if (source == null && t is DragTool)
                {
                    source = t;
                }
            }
            if (source != null)
            {
                tool.cursor = source.cursor;
                tool.cursorOffset = source.cursorOffset;
                HoverTextConfiguration from = source.GetComponent<HoverTextConfiguration>();
                if (from != null)
                {
                    card.HoverTextStyleSettings = from.HoverTextStyleSettings;
                    card.ToolTitleTextStyle = from.ToolTitleTextStyle;
                    card.Styles_Title = from.Styles_Title;
                    card.Styles_BodyText = from.Styles_BodyText;
                    card.Styles_Instruction = from.Styles_Instruction;
                    card.Styles_Warning = from.Styles_Warning;
                    card.Styles_Values = from.Styles_Values;
                }
            }
            // As PlayerController.OnPrefabInit does for its tools: initialise once, then wait inactive.
            go.SetActive(true);
            go.SetActive(false);
            InterfaceTool[] tools = new InterfaceTool[controller.tools.Length + 1];
            controller.tools.CopyTo(tools, 0);
            tools[tools.Length - 1] = tool;
            controller.tools = tools;
            Instance = tool;
            return tool;
        }

        public void ResetCell()
        {
            lastCell = Grid.InvalidCell;
        }

        private static Vector3 Clamp(Vector3 pos)
        {
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;
            if (world != null)
            {
                pos.x = Mathf.Clamp(pos.x, world.minimumBounds.x, world.maximumBounds.x);
                pos.y = Mathf.Clamp(pos.y, world.minimumBounds.y, world.maximumBounds.y);
            }
            return pos;
        }

        public override void OnMouseMove(Vector3 cursorPos)
        {
            try
            {
                base.OnMouseMove(cursorPos);
                int cell = Grid.PosToCell(Clamp(cursorPos));
                if (cell != lastCell && Grid.IsValidCell(cell))
                {
                    lastCell = cell;
                    BlueprintPlacer.Instance.OnCursorCell(cell);
                }
            }
            catch (System.Exception e)
            {
                PlacementPlan.WarnOnce("MouseMove", e);
            }
        }

        public override void OnLeftClickDown(Vector3 cursorPos)
        {
            try
            {
                int cell = Grid.PosToCell(Clamp(cursorPos));
                if (Grid.IsValidCell(cell))
                {
                    lastCell = cell;
                    BlueprintPlacer.Instance.OnClick(cell);
                }
            }
            catch (System.Exception e)
            {
                PlacementPlan.WarnOnce("Click", e);
            }
        }

        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.TryConsume(Action.RotateBuilding))
            {
                BlueprintPlacer.Instance.ToggleMirror();
                return;
            }
            Action action = e.GetAction();
            if (action >= Action.Plan1 && action <= Action.Plan10 && e.TryConsume(action))
            {
                // DragTool.HandlePriortyKeysDown: 1-9 basic, 0 top priority.
                int n = action - Action.Plan1 + 1;
                if (ToolMenu.Instance != null && ToolMenu.Instance.PriorityScreen != null)
                {
                    ToolMenu.Instance.PriorityScreen.SetScreenPriority(n <= 9
                        ? new PrioritySetting(PriorityScreen.PriorityClass.basic, n)
                        : new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1), true);
                }
                return;
            }
            base.OnKeyDown(e);
        }

        public override void OnKeyUp(KButtonEvent e)
        {
            Action action = e.GetAction();
            if (action >= Action.Plan1 && action <= Action.Plan10)
            {
                e.TryConsume(action);
                return;
            }
            base.OnKeyUp(e);
        }

        public override void OnFocus(bool focus)
        {
            base.OnFocus(focus);
            BlueprintPlacer.Instance.OnFocus(focus);
        }

        public override string GetDeactivateSound()
        {
            return "Tile_Cancel";
        }

        // Runs only while the tool's object is active, that is while placing.
        private void Update()
        {
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.Z))
            {
                BlueprintPlacer.Instance.UndoFromKey();
            }
        }
    }

    /// <summary>
    /// The placement card: title, the game's click/back instructions, then the placer's cached lines. It stands beside
    /// the ghost, not at the pointer, which is in the middle of what the player is placing.
    /// </summary>
    internal sealed class BlueprintPlaceHoverCard : HoverTextConfiguration
    {
        private const int LineHeight = 26;
        private const int Indent = 8;
        private const float Gap = 16f;

        /// <summary>The card as last drawn; before that, about its usual size.</summary>
        private Vector2 size = new Vector2(280f, 160f);

        public override void UpdateHoverElements(List<KSelectable> hoverObjects)
        {
            HoverTextScreen screen = HoverTextScreen.Instance;
            if (screen == null)
            {
                return;
            }
            try
            {
                Draw(screen);
            }
            catch (System.Exception e)
            {
                // Called every frame from InterfaceTool.LateUpdate: warn once, never throw into Unity.
                PlacementPlan.WarnOnce("Hover", e);
            }
        }

        private void Draw(HoverTextScreen screen)
        {
            HoverTextDrawer drawer = screen.BeginDrawing();
            BlueprintPlacer placer = BlueprintPlacer.Instance;
            int cell = Grid.PosToCell(Camera.main.ScreenToWorldPoint(KInputManager.GetMousePos()));
            if (!placer.IsPlacing || !Grid.IsValidCell(cell) || ClusterManager.Instance == null
                || Grid.WorldIdx[cell] != ClusterManager.Instance.activeWorldId)
            {
                drawer.EndDrawing();
                return;
            }
            if (placer.GhostBounds(out Bounds ghost))
            {
                drawer.BeginDrawing(Beside(screen, drawer.skin, ghost));
            }
            drawer.BeginShadowBar();
            ToolName = placer.HoverTitle;
            ActionName = placer.HoverAction;
            DrawTitle(screen, drawer);
            DrawInstructions(screen, drawer);
            TextStyleSetting body = Styles_BodyText.Standard;
            TextStyleSetting warning = HoverTextStyleSettings != null && HoverTextStyleSettings.Length > 1
                ? HoverTextStyleSettings[1] : Styles_Warning.Standard;
            for (int i = 0; i < placer.HoverCount; i++)
            {
                drawer.NewLine(LineHeight);
                drawer.AddIndent(Indent);
                drawer.DrawText(placer.HoverText[i], placer.HoverWarn[i] && warning != null ? warning : body);
            }
            drawer.EndShadowBar();
            size = drawer.shadowBars.entries[0].rect.sizeDelta;
            drawer.EndDrawing();
        }

        /// <summary>
        /// Where to start drawing so that the card is clear of the ghost: right of it, else left, below or above; for a
        /// ghost that fills the screen, the screen's side away from the pointer.
        /// </summary>
        private Vector2 Beside(HoverTextScreen screen, HoverTextDrawer.Skin skin, Bounds ghost)
        {
            RectTransform area = (RectTransform)screen.transform.parent;
            Camera view = area.GetComponent<Canvas>().worldCamera;
            Vector2 low = Point(area, view, Camera.main.WorldToScreenPoint(ghost.min));
            Vector2 high = Point(area, view, Camera.main.WorldToScreenPoint(ghost.max));
            Vector2 pointer = Point(area, view, KInputManager.GetMousePos());
            float lastX = area.rect.width - size.x - Gap;
            float lastY = size.y + Gap - area.rect.height;
            // The card's top left corner; y is 0 at the top of the screen and goes down to minus its height.
            float x = Mathf.Clamp(pointer.x, Gap, Mathf.Max(Gap, lastX));
            float y = Mathf.Clamp(pointer.y, Mathf.Min(-Gap, lastY), -Gap);
            if (high.x + Gap <= lastX)
            {
                x = Mathf.Max(Gap, high.x + Gap);
            }
            else if (low.x - Gap - size.x >= Gap)
            {
                x = Mathf.Min(lastX, low.x - Gap - size.x);
            }
            else if (low.y - Gap >= lastY)
            {
                y = Mathf.Min(-Gap, low.y - Gap);
            }
            else if (high.y + Gap + size.y <= -Gap)
            {
                y = Mathf.Max(lastY, high.y + Gap + size.y);
            }
            else
            {
                x = pointer.x < area.rect.width / 2f ? lastX : Gap;
            }
            return new Vector2(x + skin.shadowBarBorder.x, y - skin.shadowBarBorder.y) - skin.baseOffset;
        }

        /// <summary>A screen point in the drawer's coordinates, from the top left corner (as HoverTextScreen.BeginDrawing).</summary>
        private static Vector2 Point(RectTransform area, Camera view, Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, view, out Vector2 local);
            return new Vector2(local.x - area.rect.xMin, local.y - area.rect.yMax);
        }
    }
}
