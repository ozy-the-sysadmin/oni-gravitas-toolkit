using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.SteamDeck.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// With a building or an area tool in hand: the D-pad steps the cursor one cell (held, it repeats), L1 / R1 tapped
    /// step the building's material or the tool's filter (or the Priority tool's priority), and the world shows a white
    /// bracket on the cursor's cell (round the whole footprint for a building), a gold dot where a line or box started,
    /// the line's length or the box's size, and a chip under the ghost: the game's reason when the spot is refused, else
    /// the temperatures under it. Everything is recomputed only when the cell, the tool or the line changes.
    /// </summary>
    internal static class DeckPlacing
    {
        private const float RepeatAfter = 0.25f;
        private const float RepeatEvery = 0.1f;
        private const float Corner = 9f;
        private const float Arm = 3f;

        private static global::Action dpadHeld = global::Action.NumActions;
        private static float nextRepeat;
        private static Vector2 pending;
        private static int pendingFrames;

        private static RectTransform layer;
        private static RectTransform bracket;
        private static RectTransform anchor;
        private static RectTransform readout;
        private static LocText readoutText;
        private static RectTransform chip;
        private static Image chipPlate;
        private static LocText chipText;
        private static bool chipRefused;

        private static int lastCell = Grid.InvalidCell;
        private static InterfaceTool lastTool;
        private static Orientation lastOrientation;
        private static int lastLength = -1;
        private static Tag lastMaterial;
        private static string lastFilter;
        private static Vector3 lastCamera;
        private static float lastZoom;

        /// <summary>A building or an area tool is in hand.</summary>
        public static bool InHand => DeckHud.BuildingInHand || DeckHud.ToolInHand != null;

        // ---- The D-pad ----

        private static bool IsDpad(global::Action action)
        {
            return action == global::Action.ManageSkills || action == global::Action.ManageResearch
                || action == global::Action.ManageStarmap || action == global::Action.ManagePriorities;
        }

        /// <summary>A D-pad press or release with something in hand steps the cursor; true when taken.</summary>
        public static bool OnDpad(global::Action action, bool down)
        {
            if (!IsDpad(action) || !InHand || !DeckHud.Shown)
            {
                return false;
            }
            if (down)
            {
                Step(action);
                dpadHeld = action;
                nextRepeat = Time.unscaledTime + RepeatAfter;
            }
            else if (dpadHeld == action)
            {
                dpadHeld = global::Action.NumActions;
            }
            return true;
        }

        private static void Step(global::Action dpad)
        {
            int dx = dpad == global::Action.ManageResearch ? 1 : dpad == global::Action.ManagePriorities ? -1 : 0;
            int dy = dpad == global::Action.ManageSkills ? 1 : dpad == global::Action.ManageStarmap ? -1 : 0;
            int cell = CursorCell();
            if (!Grid.IsValidCell(cell))
            {
                return;
            }
            if (PlayerController.Instance.ActiveTool is BuildTool build && build.Dragging)
            {
                // A building's line stays straight: once it has an axis, a step across it is ignored.
                Grid.CellToXY(Grid.PosToCell(build.downPos), out int x0, out int y0);
                Grid.CellToXY(cell, out int x1, out int y1);
                if (x1 != x0 && dy != 0 || y1 != y0 && dx != 0)
                {
                    return;
                }
            }
            int next = Grid.OffsetCell(cell, dx, dy);
            if (!Grid.IsValidCell(next))
            {
                return;
            }
            Vector3 world = Grid.CellToPosCCC(next, Grid.SceneLayer.Front);
            Camera camera = Camera.main;
            Vector3 screen = camera.WorldToScreenPoint(world);
            // Near the screen's edge the camera follows (the bar on top, the corner buttons at the bottom).
            float margin = Screen.height * 0.12f;
            if (screen.x < margin || screen.x > Screen.width - margin || screen.y < margin * 1.2f || screen.y > Screen.height - margin)
            {
                Vector3 shift = camera.ScreenToWorldPoint(new Vector3(Screen.width / 2f, Screen.height / 2f, screen.z)) - camera.ScreenToWorldPoint(screen);
                CameraController.Instance.SetPosition(CameraController.Instance.transform.position - new Vector3(shift.x, shift.y, 0f) * 0.25f);
                screen = camera.WorldToScreenPoint(world);
            }
            // A step is a gamepad move: the game's virtual cursor takes over from the mouse (trackpad), and the cursor is put
            // again for a few frames because the virtual input module, coming on, puts it back where the mouse was.
            if (!KInputManager.currentControllerIsGamepad && Global.GetInputManager().GetControllerCount() > 1)
            {
                KInputManager.currentControllerIsGamepad = true;
                KInputManager.InputChange.Invoke();
            }
            pending = screen;
            pendingFrames = 5;
            Put(screen);
        }

        private static void Put(Vector2 screen)
        {
            KInputManager.virtualCursorPos = new Vector3F(screen.x, screen.y, 0f);
            DeckCursor.MoveTo(screen);
        }

        public static int CursorCell()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return Grid.InvalidCell;
            }
            Vector3 mouse = KInputManager.GetMousePos();
            mouse.z = -camera.transform.position.z;
            return Grid.PosToCell(camera.ScreenToWorldPoint(mouse));
        }

        /// <summary>The building in hand cannot go on the cursor's cell (the chip shows why).</summary>
        public static bool Refused => chip != null && chip.gameObject.activeInHierarchy && chipRefused;

        // ---- L1 / R1 ----

        /// <summary>A tap of L1 / R1 means something here (a material, a filter, a priority); a hold still zooms.</summary>
        public static bool WantsBumpers => DeckHud.Shown && (DeckHud.BuildingInHand ? Selector() != null : Filters(DeckHud.ToolInHand) != null || DeckHud.ToolInHand is PrioritizeTool);

        public static void Bumper(bool up)
        {
            try
            {
                if (DeckHud.BuildingInHand)
                {
                    StepMaterial(up);
                }
                else if (DeckHud.ToolInHand is PrioritizeTool)
                {
                    StepPriority(up);
                }
                else
                {
                    StepFilter(DeckHud.ToolInHand, up);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Bumper", e);
            }
        }

        internal static MaterialSelector Selector()
        {
            ProductInfoScreen info = PlanScreen.Instance != null ? PlanScreen.Instance.ProductInfoScreen : null;
            MaterialSelectionPanel panel = info != null ? info.materialSelectionPanel : null;
            return panel != null && panel.materialSelectors.Count > 0 ? panel.materialSelectors[0] : null;
        }

        /// <summary>The materials the selector shows (discovered ones, or all in sandbox), in its order.</summary>
        internal static List<Tag> Candidates(MaterialSelector selector)
        {
            List<KeyValuePair<int, Tag>> order = new List<KeyValuePair<int, Tag>>();
            foreach (KeyValuePair<Tag, KToggle> toggle in selector.ElementToggles)
            {
                if (toggle.Value != null && toggle.Value.gameObject.activeSelf)
                {
                    order.Add(new KeyValuePair<int, Tag>(toggle.Value.transform.GetSiblingIndex(), toggle.Key));
                }
            }
            order.Sort((a, b) => a.Key.CompareTo(b.Key));
            List<Tag> list = new List<Tag>(order.Count);
            foreach (KeyValuePair<int, Tag> pair in order)
            {
                list.Add(pair.Value);
            }
            return list;
        }

        /// <summary>The materials the selector shows that may be chosen (enough stored), in its order.</summary>
        internal static List<Tag> Materials(MaterialSelector selector)
        {
            List<Tag> list = Candidates(selector);
            list.RemoveAll(tag => !selector.IsEnoughMass(tag));
            return list;
        }

        /// <summary>The next material, wrapping (a firm pulse when it wraps).</summary>
        private static void StepMaterial(bool up)
        {
            MaterialSelector selector = Selector();
            List<Tag> list = Materials(selector);
            if (list.Count < 2)
            {
                return;
            }
            int index = list.IndexOf(selector.CurrentSelectedElement);
            int next = index < 0 ? (up ? 0 : list.Count - 1) : index + (up ? 1 : -1);
            if (next < 0 || next >= list.Count)
            {
                DeckHaptics.Firm();
                next = (next + list.Count) % list.Count;
            }
            Choose(selector, list[next]);
        }

        /// <summary>
        /// Puts a material in hand when it may be chosen. Choosing it rebuilds the ghost, which turns it back and puts the
        /// building's overlay back: both are restored. <paramref name="sound"/>: the Deck's click (a caller with its own
        /// click passes false).
        /// </summary>
        internal static void Choose(MaterialSelector selector, Tag material, bool sound = true)
        {
            if (selector == null || material == selector.CurrentSelectedElement || !selector.IsEnoughMass(material))
            {
                return;
            }
            Orientation orientation = BuildTool.Instance != null ? BuildTool.Instance.GetBuildingOrientation : Orientation.Neutral;
            HashedString overlay = OverlayScreen.Instance != null ? OverlayScreen.Instance.mode : OverlayModes.None.ID;
            selector.TrySelectMaterial(material, PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.activeRecipe);
            if (BuildTool.Instance != null && PlayerController.Instance.ActiveTool == BuildTool.Instance
                && BuildTool.Instance.GetBuildingOrientation != orientation)
            {
                BuildTool.Instance.SetToolOrientation(orientation);
            }
            if (OverlayScreen.Instance != null && OverlayScreen.Instance.mode != overlay)
            {
                OverlayScreen.Instance.ToggleOverlay(overlay);
            }
            if (sound)
            {
                DeckWheels.PlaySound("HUD_Click");
            }
        }

        /// <summary>
        /// The tool's filters when it has one exclusive list free to change (Cancel, Deconstruct...), else null: under a
        /// network overlay the overlay sets the filter and L1 / R1 zoom.
        /// </summary>
        private static ToolParameterMenu.ToggleData[] Filters(InterfaceTool tool)
        {
            if (!(tool is FilteredDragTool filtered) || filtered.currentFilters == null || filtered.currentFilters.Length < 2)
            {
                return null;
            }
            foreach (ToolParameterMenu.ToggleData filter in filtered.currentFilters)
            {
                if (filter.isToggleInclusive || filter.state == ToolParameterMenu.ToggleState.Disabled)
                {
                    return null;
                }
            }
            return filtered.currentFilters;
        }

        private static void StepFilter(InterfaceTool tool, bool up)
        {
            ToolParameterMenu.ToggleData[] filters = Filters(tool);
            if (filters == null)
            {
                return;
            }
            int on = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].IsOn)
                {
                    on = i;
                }
            }
            int next = on + (up ? 1 : -1);
            if (next < 0 || next >= filters.Length)
            {
                DeckHaptics.Firm();
                next = (next + filters.Length) % filters.Length;
            }
            if (ToolMenu.Instance.toolParameterMenu.TryClickToggle(filters[next].name))
            {
                DeckWheels.PlaySound("HUD_Click");
            }
        }

        private static void StepPriority(bool up)
        {
            PriorityScreen screen = ToolMenu.Instance.PriorityScreen;
            PrioritySetting setting = screen.GetLastSelectedPriority();
            int value = setting.priority_class == PriorityScreen.PriorityClass.topPriority ? 10 : Mathf.Max(1, setting.priority_value);
            value += up ? 1 : -1;
            if (value < 1 || value > 10)
            {
                DeckHaptics.Firm();
                return;
            }
            screen.SetScreenPriority(value == 10 ? new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1)
                : new PrioritySetting(PriorityScreen.PriorityClass.basic, value), play_sound: true);
        }

        // ---- Once a frame ----

        public static void Tick()
        {
            if (pendingFrames > 0)
            {
                pendingFrames--;
                Put(pending);
            }
            if (dpadHeld != global::Action.NumActions)
            {
                if (!InHand)
                {
                    dpadHeld = global::Action.NumActions;
                }
                else if (Time.unscaledTime >= nextRepeat)
                {
                    nextRepeat = Time.unscaledTime + RepeatEvery;
                    Step(dpadHeld);
                }
            }
            if (!DeckHud.Shown || !InHand || DeckInput.Mode is WheelMode)
            {
                Hide();
                return;
            }
            try
            {
                Draw();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Placing", e);
                Hide();
            }
        }

        private static void Hide()
        {
            if (layer != null && layer.gameObject.activeSelf)
            {
                layer.gameObject.SetActive(false);
                lastCell = Grid.InvalidCell;
                lastTool = null;
            }
        }

        public static void Forget()
        {
            if (layer != null)
            {
                UnityEngine.Object.Destroy(layer.gameObject);
            }
            layer = null;
            dpadHeld = global::Action.NumActions;
            lastCell = Grid.InvalidCell;
            lastTool = null;
        }

        private static void Build()
        {
            layer = UiKit.Rect(DeckHud.Root, "GravitasToolkitDeckPlacing");
            UiKit.Stretch(layer);
            layer.SetAsFirstSibling();
            bracket = UiKit.Rect(layer, "Bracket");
            bracket.anchorMin = bracket.anchorMax = bracket.pivot = new Vector2(0f, 0f);
            foreach (Vector2 c in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
            {
                RectTransform corner = UiKit.Rect(bracket, "Corner");
                corner.anchorMin = corner.anchorMax = corner.pivot = c;
                corner.anchoredPosition = Vector2.zero;
                corner.sizeDelta = new Vector2(Corner, Corner);
                Shadowed(corner, new Vector2(0f, c.y), new Vector2(1f, c.y), Arm);
                Shadowed(corner, new Vector2(c.x, 0f), new Vector2(c.x, 1f), Arm);
            }
            anchor = UiKit.Rect(layer, "Anchor");
            anchor.anchorMin = anchor.anchorMax = new Vector2(0f, 0f);
            anchor.pivot = new Vector2(0.5f, 0.5f);
            anchor.sizeDelta = new Vector2(14f, 14f);
            UiKit.Image(anchor, Color.black, UiGlyphs.Dot);
            UiKit.Image(UiKit.Fill(anchor, "Dot", 2f, 2f, 2f, 2f), DeckLook.Hold, UiGlyphs.Dot);

            readout = UiKit.Rect(layer, "Readout");
            readout.anchorMin = readout.anchorMax = readout.pivot = new Vector2(0f, 0f);
            DeckLook.Plate(UiKit.Fill(readout, "Plate"), new Color32(16, 18, 24, 224));
            readoutText = DeckLook.Text(UiKit.Fill(readout, "Text", 8f, 0f, 6f, 0f), string.Empty, false, 17, Color.white, true, TextAlignmentOptions.Left);
            readoutText.richText = true;

            chip = UiKit.Rect(layer, "Chip");
            chip.anchorMin = chip.anchorMax = new Vector2(0f, 0f);
            chip.pivot = new Vector2(0.5f, 1f);
            chipPlate = DeckLook.Plate(UiKit.Fill(chip, "Plate"), new Color32(20, 22, 30, 235));
            chipText = DeckLook.Text(UiKit.Fill(chip, "Text", 8f, 0f, 8f, 0f), string.Empty, false, 15, Color.white, true, TextAlignmentOptions.Center);
            chipText.richText = true;
            // The chip names what is under the cursor: above the HUD's plates (the column), unlike the world markers.
            Canvas hud = layer.GetComponentInParent<Canvas>();
            Canvas chipCanvas = chip.gameObject.AddComponent<Canvas>();
            chipCanvas.overrideSorting = true;
            chipCanvas.sortingOrder = (hud != null ? hud.sortingOrder : 0) + 1;
            foreach (Graphic graphic in layer.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
            }
        }

        /// <summary>A white bar along one edge of the corner (anchors <paramref name="min"/> to <paramref name="max"/>), over a dark edge 1 px wider all round.</summary>
        private static void Shadowed(RectTransform corner, Vector2 min, Vector2 max, float thickness)
        {
            bool horizontal = Mathf.Approximately(min.y, max.y);
            for (int pass = 0; pass < 2; pass++)
            {
                RectTransform bar = UiKit.Rect(corner, pass == 0 ? "Edge" : "Bar");
                bar.anchorMin = min;
                bar.anchorMax = max;
                bar.pivot = horizontal ? new Vector2(0.5f, min.y) : new Vector2(min.x, 0.5f);
                bar.anchoredPosition = Vector2.zero;
                float grow = pass == 0 ? 2f : 0f;
                bar.sizeDelta = horizontal ? new Vector2(grow, thickness + grow) : new Vector2(thickness + grow, grow);
                UiKit.Image(bar, pass == 0 ? new Color(0f, 0f, 0f, 0.75f) : Color.white);
            }
        }

        private static void Draw()
        {
            if (layer == null)
            {
                Build();
            }
            layer.gameObject.SetActive(true);
            InterfaceTool tool = PlayerController.Instance.ActiveTool;
            int cell = CursorCell();
            DragTool drag = tool as DragTool;
            bool dragging = drag != null && drag.Dragging;
            int length = dragging ? Length(drag, cell) : -1;
            Orientation orientation = tool is BuildTool build ? build.GetBuildingOrientation : Orientation.Neutral;
            MaterialSelector selector = DeckHud.BuildingInHand ? Selector() : null;
            Tag material = selector != null ? selector.CurrentSelectedElement : Tag.Invalid;
            string filter = FilterKey(tool);
            Vector3 camera = CameraController.Instance.transform.position;
            float zoom = Camera.main.orthographicSize;
            if (cell == lastCell && tool == lastTool && orientation == lastOrientation && length == lastLength && material == lastMaterial
                && filter == lastFilter && camera == lastCamera && Mathf.Approximately(zoom, lastZoom))
            {
                return;
            }
            lastCell = cell;
            lastTool = tool;
            lastOrientation = orientation;
            lastLength = length;
            lastMaterial = material;
            lastFilter = filter;
            lastCamera = camera;
            lastZoom = zoom;
            if (!Grid.IsValidCell(cell))
            {
                bracket.gameObject.SetActive(false);
                chip.gameObject.SetActive(false);
                return;
            }
            BuildingDef def = DeckHud.BuildingInHand && PlanScreen.Instance.ProductInfoScreen != null ? PlanScreen.Instance.ProductInfoScreen.currentDef : null;
            Rect box = def != null && !(tool is BaseUtilityBuildTool) ? Footprint(def, cell, orientation) : CellRect(cell);
            bracket.gameObject.SetActive(true);
            bracket.anchoredPosition = box.min;
            bracket.sizeDelta = box.size;

            anchor.gameObject.SetActive(dragging);
            readout.gameObject.SetActive(dragging);
            if (dragging)
            {
                int start = Grid.PosToCell(drag.downPos);
                anchor.anchoredPosition = CellRect(start).center;
                string text = drag is BuildTool || drag is BaseUtilityBuildTool
                    ? length.ToString()
                    : BoxText(start, cell);
                UiKit.SetText(readoutText, text);
                float width = readoutText.GetPreferredValues(text).x + 16f;
                readout.sizeDelta = new Vector2(width, 28f);
                readout.anchoredPosition = new Vector2(box.xMax + 8f, box.yMax - 4f);
            }

            string chipLine = def != null ? PlacingChip(def, tool, cell, orientation, out bool bad) : ToolChip(tool, out bad);
            chip.gameObject.SetActive(!string.IsNullOrEmpty(chipLine));
            if (!string.IsNullOrEmpty(chipLine))
            {
                UiKit.SetText(chipText, chipLine);
                chipRefused = bad;
                chipPlate.color = bad ? (Color)new Color32(190, 52, 44, 240) : (Color)new Color32(20, 22, 30, 235);
                float width = chipText.GetPreferredValues(chipLine).x + 16f;
                chip.sizeDelta = new Vector2(width, 24f);
                Vector2 size = layer.rect.size;
                float x = Mathf.Clamp(box.center.x, width / 2f + 8f, size.x - width / 2f - 8f);
                float y = box.yMin - 8f;
                if (y - 24f < 110f)
                {
                    y = box.yMax + 8f + 24f;
                }
                chip.anchoredPosition = new Vector2(x, y);
            }
        }

        /// <summary>The line's cells: a pipe or wire's path, else the cells from the start to the cursor along the longer axis.</summary>
        internal static int Length(DragTool drag, int cell)
        {
            if (drag is BaseUtilityBuildTool utility)
            {
                return Mathf.Max(1, utility.path.Count);
            }
            Grid.CellToXY(Grid.PosToCell(drag.downPos), out int x0, out int y0);
            Grid.CellToXY(cell, out int x1, out int y1);
            return drag is BuildTool ? Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) + 1 : (Mathf.Abs(x1 - x0) + 1) * 1000 + Mathf.Abs(y1 - y0) + 1;
        }

        private static string BoxText(int start, int cell)
        {
            Grid.CellToXY(start, out int x0, out int y0);
            Grid.CellToXY(cell, out int x1, out int y1);
            return string.Format(DeckText.BOX_SIZE, Mathf.Abs(x1 - x0) + 1, Mathf.Abs(y1 - y0) + 1);
        }

        /// <summary>A cell's rectangle in the layer's units.</summary>
        private static Rect CellRect(int cell)
        {
            Vector3 low = Grid.CellToPos(cell);
            return ScreenRect(low, low + new Vector3(Grid.CellSizeInMeters, Grid.CellSizeInMeters, 0f));
        }

        private static Rect Footprint(BuildingDef def, int cell, Orientation orientation)
        {
            int minX = 0, minY = 0, maxX = 0, maxY = 0;
            foreach (CellOffset offset in def.PlacementOffsets)
            {
                CellOffset rotated = Rotatable.GetRotatedCellOffset(offset, orientation);
                minX = Mathf.Min(minX, rotated.x);
                minY = Mathf.Min(minY, rotated.y);
                maxX = Mathf.Max(maxX, rotated.x);
                maxY = Mathf.Max(maxY, rotated.y);
            }
            Vector3 origin = Grid.CellToPos(cell);
            Rect rect = ScreenRect(origin + new Vector3(minX, minY, 0f), origin + new Vector3(maxX + 1, maxY + 1, 0f));
            if (maxX - minX + 1 > 2)
            {
                rect.xMin -= 4f;
                rect.xMax += 4f;
                rect.yMin -= 4f;
                rect.yMax += 4f;
            }
            return rect;
        }

        private static Rect ScreenRect(Vector3 worldMin, Vector3 worldMax)
        {
            Camera camera = Camera.main;
            Vector2 a = Local(camera.WorldToScreenPoint(worldMin));
            Vector2 b = Local(camera.WorldToScreenPoint(worldMax));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>A screen point in the layer's units from its bottom-left corner.</summary>
        private static Vector2 Local(Vector3 screen)
        {
            Vector2 local = UiKit.Local(layer, screen);
            return local - layer.rect.min;
        }

        // ---- The chips ----

        /// <summary>The game's refusal, else the coolest and hottest cell under the footprint (and the priority when not 5).</summary>
        private static string PlacingChip(BuildingDef def, InterfaceTool tool, int cell, Orientation orientation, out bool bad)
        {
            bad = false;
            if (tool is BuildTool build && build.visualizer != null)
            {
                string reason = null;
                bool valid = def.IsValidPlaceLocation(build.visualizer, cell, orientation, out reason)
                    || def.IsValidReplaceLocation(Grid.CellToPos(cell), orientation, def.ReplacementLayer, def.ObjectLayer);
                if (!valid && !string.IsNullOrEmpty(reason))
                {
                    bad = true;
                    return reason;
                }
            }
            bool any = TemperaturesUnder(def, cell, orientation, out float low, out float high);
            string text = !any ? string.Empty
                : Mathf.Approximately(low, high) ? GameUtil.GetFormattedTemperature(low)
                : string.Format(DeckText.TEMPERATURE_RANGE, GameUtil.GetFormattedTemperature(low, displayUnits: false), GameUtil.GetFormattedTemperature(high));
            string priority = PriorityTag(PlanScreen.Instance.GetBuildingPriority());
            if (priority.Length > 0)
            {
                text = text.Length > 0 ? text + "  " + priority : priority;
            }
            return text;
        }

        /// <summary>The coolest and hottest cell with mass under the footprint; false when all of it is vacuum.</summary>
        internal static bool TemperaturesUnder(BuildingDef def, int cell, Orientation orientation, out float low, out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            foreach (CellOffset offset in def.PlacementOffsets)
            {
                int at = Grid.OffsetCell(cell, Rotatable.GetRotatedCellOffset(offset, orientation));
                if (!Grid.IsValidCell(at) || Grid.Mass[at] <= 0f)
                {
                    continue;
                }
                low = Mathf.Min(low, Grid.Temperature[at]);
                high = Mathf.Max(high, Grid.Temperature[at]);
            }
            return low != float.MaxValue;
        }

        internal static string PriorityTag(PrioritySetting setting)
        {
            if (setting.priority_class == PriorityScreen.PriorityClass.topPriority)
            {
                return "<color=#e6a7c6>P!!</color>";
            }
            return setting.priority_value != 5 && setting.priority_value >= 1 ? "<color=#e6a7c6>P" + setting.priority_value + "</color>" : string.Empty;
        }

        /// <summary>The tool's name, its filter and its priority: "Deconstruct · All · P5".</summary>
        private static string ToolChip(InterfaceTool tool, out bool bad)
        {
            bad = false;
            if (tool == null)
            {
                return null;
            }
            List<string> parts = new List<string>(3);
            if (tool is PrioritizeTool)
            {
                PrioritySetting setting = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
                return setting.priority_class == PriorityScreen.PriorityClass.topPriority ? (string)DeckText.TOP_PRIORITY
                    : string.Format(DeckText.PRIORITY, Mathf.Max(1, setting.priority_value));
            }
            parts.Add(DeckOverlays.ToolName(tool));
            ToolParameterMenu.ToggleData[] filters = Filters(tool);
            if (filters != null)
            {
                foreach (ToolParameterMenu.ToggleData filter in filters)
                {
                    if (filter.IsOn)
                    {
                        parts.Add("<size=13><color=#c8ccd8>" + Strings.Get("STRINGS.UI.TOOLS.FILTERLAYERS." + filter.name + ".NAME") + "</color></size>");
                    }
                }
            }
            if (UsesPriority(tool))
            {
                PrioritySetting setting = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
                parts.Add("<size=13><color=#c8ccd8>" + (setting.priority_class == PriorityScreen.PriorityClass.topPriority ? "P!!" : "P" + Mathf.Max(1, setting.priority_value)) + "</color></size>");
            }
            return string.Join(" · ", parts.ToArray());
        }

        /// <summary>The tools whose errands carry the tools' priority.</summary>
        private static bool UsesPriority(InterfaceTool tool)
        {
            return tool is DigTool || tool is DeconstructTool || tool is EmptyPipeTool || tool is HarvestTool || tool is MopTool
                || tool is ClearTool || tool is AttackTool || tool is CaptureTool;
        }

        private static string FilterKey(InterfaceTool tool)
        {
            ToolParameterMenu.ToggleData[] filters = Filters(tool);
            string key = string.Empty;
            if (filters != null)
            {
                foreach (ToolParameterMenu.ToggleData filter in filters)
                {
                    if (filter.IsOn)
                    {
                        key = filter.name;
                    }
                }
            }
            if (ToolMenu.Instance != null && ToolMenu.Instance.PriorityScreen != null)
            {
                PrioritySetting setting = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
                key += (int)setting.priority_class + ":" + setting.priority_value;
            }
            if (PlanScreen.Instance != null && DeckHud.BuildingInHand)
            {
                PrioritySetting build = PlanScreen.Instance.GetBuildingPriority();
                key += "/" + (int)build.priority_class + ":" + build.priority_value;
            }
            return key;
        }
    }
}
