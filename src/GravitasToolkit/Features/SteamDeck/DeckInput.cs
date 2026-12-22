using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Something that takes the controller's buttons and cursor stick while it is open (a wheel, the building grid).
    /// </summary>
    internal interface IDeckMode
    {
        /// <summary>A button changed; true when the mode used it (the game does not see it).</summary>
        bool OnButton(global::Action action, bool down);

        /// <summary>Once per frame with the cursor stick (screen directions, length 0 to about 1).</summary>
        void Tick(Vector2 stick);

        /// <summary>
        /// The mode aims with the cursor stick, so the cursor does not move while it is open (a wheel). Lists and
        /// focus leave it free: the stick and the trackpad move it, touch and A on what is under it still work.
        /// </summary>
        bool HoldsCursor { get; }

        void Close();
    }

    /// <summary>
    /// Filters the controller's events before the game sees them: tells a tap of the three wheel buttons from a hold,
    /// gives an open wheel the buttons it uses, and turns the area tools' hold into two presses.
    /// Every event updates the controller's button state, swallowed or not, so the game's polling does not repeat it.
    /// </summary>
    internal static class DeckInput
    {
        private static float HoldSeconds => Options.Instance.SteamDeckHoldSeconds;

        private static KInputController pad;
        private static global::Action held = global::Action.NumActions;
        private static float heldSince;
        private static IDeckMode mode;

        private static readonly bool[] swallowUp = new bool[(int)global::Action.NumActions + 1];
        private static readonly global::Action[] modeButtons =
        {
            global::Action.MouseLeft, global::Action.MouseRight, global::Action.ZoomIn, global::Action.ZoomOut,
            global::Action.CopyBuilding, global::Action.Dig, global::Action.RotateBuilding, global::Action.Overlay1, global::Action.BuildingCancel,
            global::Action.ManageSkills, global::Action.ManageResearch, global::Action.ManageStarmap, global::Action.ManagePriorities,
        };

        private static bool areaStarted;
        private static bool areaWaitsForConfirm;
        private static bool swallowLeftUp;
        private static int pressCell = Grid.InvalidCell;

        /// <summary>Test entry: the cursor stick as the wheels read it (null = the controller's).</summary>
        internal static Vector2? StickOverride { get; set; }

        /// <summary>Test entry: the camera stick (null = the controller's).</summary>
        internal static Vector2? CameraStickOverride { get; set; }

        /// <summary>A mode is open that takes the cursor stick: the cursor does not move.</summary>
        public static bool HoldsCursor => mode != null && mode.HoldsCursor;

        /// <summary>A wheel or grid is open: the camera does not move (a wheel aims with its stick).</summary>
        public static bool HoldsCamera => mode != null;

        public static IDeckMode Mode => mode;

        /// <summary>
        /// The action of the overlays button: the Oxygen overlay's, which the mod's layout sends from R2; else Rotate (R4 in
        /// Klei's layout), which gives the overlays only when nothing in hand turns.
        /// </summary>
        public static global::Action OverlayButton => DeckLayout.TriggerAction(true) == global::Action.Overlay1
            ? global::Action.Overlay1 : global::Action.RotateBuilding;

        /// <summary>The wheel button being held before its wheel opens, or NumActions.</summary>
        public static global::Action Held => held;

        /// <summary>The first press of a two-press area tool was made; the next one confirms.</summary>
        public static bool AreaWaitsForConfirm => areaWaitsForConfirm;

        /// <summary>
        /// The actions whose hold opens a wheel, whichever button Steam's layout sends them from (the default Deck layout:
        /// an upper back button for Copy Building and Rotate, X for Dig): Y (Building Cancel) builds, Dig tools,
        /// <see cref="OverlayButton"/> overlays, any D-pad direction (Skills, Research, Starmap, Priorities) the management
        /// screens. Rotate as the overlays button is left to the game while a building is being placed, where it rotates.
        /// </summary>
        public static bool IsWheelButton(global::Action action)
        {
            switch (action)
            {
                case global::Action.BuildingCancel:
                case global::Action.Dig:
                case global::Action.ManageSkills:
                case global::Action.ManageResearch:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                    return true;
                case global::Action.Overlay1:
                    return OverlayButton == global::Action.Overlay1;
                case global::Action.RotateBuilding:
                    return OverlayButton == global::Action.RotateBuilding && !Turns();
                default:
                    return false;
            }
        }

        /// <summary>
        /// Buttons the mod times itself besides the wheels: R5 (tap: the colony panel) and, with the compact interface,
        /// View (tap: pause, on release; hold: speed 1, then 2, then 3 while it is held).
        /// </summary>
        private static bool IsTimedButton(global::Action action)
        {
            return action == global::Action.ManageDiagnostics
                || action == global::Action.TogglePause && Hud.DeckHud.Shown;
        }

        /// <summary>
        /// A wheel may open now: none over a modal screen (the pause menu, dialogs, options, load and save, the mod's own
        /// windows) or a Blueprints menu or dialog, and over a management screen only the D-pad's, which switches screens.
        /// </summary>
        private static bool WheelAllowed(bool menuWheel)
        {
            if (ModalScreens.AnyShown() || Features.Blueprints.Ui.BpHost.WantsKeysFirst)
            {
                return false;
            }
            ManagementMenu menu = ManagementMenu.Instance;
            return menu == null || menu.activeScreen == null || menuWheel;
        }

        private static bool IsMenuButton(global::Action action)
        {
            return action == global::Action.ManageSkills || action == global::Action.ManageResearch
                || action == global::Action.ManageStarmap || action == global::Action.ManagePriorities;
        }

        /// <summary>A building that turns is in hand: R4 rotates it.</summary>
        private static bool Turns()
        {
            return PlayerController.Instance != null && PlayerController.Instance.ActiveTool is BuildTool build && build.CanRotate();
        }

        private static bool Placing()
        {
            InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
            return tool is BuildTool || tool is PrebuildTool || tool is BaseUtilityBuildTool;
        }

        /// <summary>Gives the game a tap of an action this frame, as if its button had been pressed (a wheel choice).</summary>
        public static void Tap(global::Action action)
        {
            if (pad != null)
            {
                Replay(action);
            }
        }

        /// <summary>True when the event is swallowed.</summary>
        public static bool Filter(KInputController controller, global::Action action, bool down)
        {
            pad = controller;
            DeckInputLog.Action(action, down);
            // Set before routing: a mode that closes on this event reads which buttons are still down.
            controller.mActionState[(int)action] = down;
            if (action == global::Action.MouseLeft && !down)
            {
                leftUpAt = Time.unscaledTime;
            }
            bool swallow = Route(action, down);
            if (swallow)
            {
                KInputManager.SetUserActive();
            }
            if (action == global::Action.MouseLeft)
            {
                if (!down)
                {
                    DeckLongPress.Up();
                }
                else if (!swallow && mode == null)
                {
                    DeckLongPress.PadDown();
                }
            }
            return swallow;
        }

        /// <summary>The pad's button for this action is down now.</summary>
        public static bool IsDown(global::Action action)
        {
            return pad != null && pad.mActionState[(int)action];
        }

        private static bool Route(global::Action action, bool down)
        {
            // The mod's own windows first: their B is a step back, not the world's hold-B.
            if (DeckWindows.OnButton(action, down))
            {
                return true;
            }
            if (action == global::Action.MouseLeft && down && Hud.DeckHud.Shown
                && Hud.DeckTopBar.PressAt(new Vector2(KInputManager.virtualCursorPos.x, KInputManager.virtualCursorPos.y)))
            {
                swallowUp[(int)action] = true;
                return true;
            }
            if (action == global::Action.MouseRight && down && CloseGameMessage())
            {
                swallowUp[(int)action] = true;
                return true;
            }
            if (action == global::Action.MouseRight)
            {
                backDown = down;
                backSince = Time.unscaledTime;
                backFired = false;
                if (down && !Hud.DeckControls.IsOpen)
                {
                    Hud.DeckNudges.BackPressed();
                }
            }
            if (!down && swallowUp[(int)action])
            {
                swallowUp[(int)action] = false;
                return true;
            }
            if (Hud.DeckControls.OnButton(action, down))
            {
                return true;
            }
            if (action == global::Action.Escape && down && !ModalScreens.AnyShown())
            {
                // The pause menu opens: its Deck controls row opens on what the player was doing.
                Hud.DeckControls.Remember();
            }
            if (DeckMainMenu.OnButton(action, down))
            {
                return true;
            }
            if (down)
            {
                Hud.DeckTiles.Pressed(action);
                Hud.DeckColumn.Pressed(action);
            }
            if (action == global::Action.CycleSpeed && down && CameraPushed())
            {
                // A hard pan clicks the stick by accident: the speed stays.
                return true;
            }
            // View and R5 are timed even with a wheel or panel open: View pauses there, R5 closes the colony panel.
            // An Actions wheel takes its own opener (R5): its release picks, a press closes a tapped one.
            if (IsTimedButton(action) && (!down || !ModalScreens.AnyShown()) && !(action == global::Action.ManageDiagnostics && mode is ActionsWheel))
            {
                if (down)
                {
                    held = action;
                    heldSince = Time.unscaledTime;
                    return true;
                }
                if (held == action)
                {
                    held = global::Action.NumActions;
                    Tapped(action);
                    return true;
                }
                if (action == global::Action.TogglePause && speedStepping)
                {
                    speedStepping = false;
                    return true;
                }
                return action == global::Action.ManageDiagnostics;
            }
            if (action == global::Action.CameraHome)
            {
                // L3 (the mod's layout): the places overview, opened or closed; without the compact interface the
                // game's own (back to the Printing Pod).
                if (!Hud.DeckHud.Shown)
                {
                    return false;
                }
                if (down)
                {
                    Hud.DeckPlaces.Toggle();
                }
                return true;
            }
            if (mode != null)
            {
                if (mode.OnButton(action, down))
                {
                    return true;
                }
                if (!down || action == global::Action.AnalogCamera || action == global::Action.AnalogCursor)
                {
                    return false;
                }
                // Another button closes the wheel or panel, then does what it does in the world (its release included).
                Open(null);
                swallowUp[(int)action] = false;
            }
            if (DeckPlacing.OnDpad(action, down) || Bumper(action, down) || IntoSettings(action, down) || CopyButton(action, down))
            {
                return true;
            }
            if (Options.Instance.SteamDeckWheels && IsWheelButton(action) && (!down || WheelAllowed(IsMenuButton(action))))
            {
                if (down)
                {
                    held = action;
                    heldSince = Time.unscaledTime;
                    return true;
                }
                if (held == action)
                {
                    held = global::Action.NumActions;
                    Tapped(action);
                    return true;
                }
            }
            if (action == global::Action.ManageResources && down && Options.Instance.SteamDeckWheels && WheelAllowed(false))
            {
                // L5: the Cancel tool, which Y gave before Y became Build.
                CancelTool();
            }
            if (action == global::Action.ManageResources || action == global::Action.ManageDiagnostics)
            {
                // The back buttons do nothing in the game: never let them reach it.
                return true;
            }
            if (action == global::Action.MouseLeft && Options.Instance.SteamDeckTwoPress)
            {
                return TwoPress(down);
            }
            return false;
        }

        /// <summary>
        /// B on a skippable tutorial video stops it, and on the game's message dialog (tutorials, story messages) presses
        /// its close button: neither takes the right click the game's other windows close on. True when one closed.
        /// </summary>
        private static bool CloseGameMessage()
        {
            VideoScreen video = VideoScreen.Instance;
            if (video != null && video.isActiveAndEnabled && video.videoSkippable)
            {
                video.Stop();
                return true;
            }
            NotificationScreen notifications = NotificationScreen.Instance;
            MessageDialogFrame frame = notifications != null ? notifications.messageDialog : null;
            if (frame != null && frame.isActiveAndEnabled && frame.closeButton != null)
            {
                frame.closeButton.SignalClick(KKeyCode.Mouse0);
                return true;
            }
            return false;
        }

        private static void CancelTool()
        {
            ToolMenu.ToolInfo cancel = Hud.DeckOverlays.ToolByName("CancelTool");
            if (cancel != null && ToolMenu.Instance != null)
            {
                if (SelectTool.Instance != null && SelectTool.Instance.selected != null)
                {
                    SelectTool.Instance.Select(null, true);
                }
                ToolMenu.Instance.ChooseTool(cancel);
            }
        }

        /// <summary>Gives the game the tap it did not see: a press and a release of the action, this frame.</summary>
        private static void Replay(global::Action action)
        {
            pad.mEvents.Add(new KButtonEvent(pad, InputEventType.KeyDown, action));
            pad.mEvents.Add(new KButtonEvent(pad, InputEventType.KeyUp, action));
        }

        private static bool TwoPress(bool down)
        {
            if (down)
            {
                if (areaWaitsForConfirm)
                {
                    areaWaitsForConfirm = false;
                    swallowLeftUp = true;
                    pad.mEvents.Add(new KButtonEvent(pad, InputEventType.KeyUp, global::Action.MouseLeft));
                    return true;
                }
                // A building: a tap places one; only A held while the cursor moves draws a line (pipes, wires and area
                // tools keep the two presses: one of them alone is rarely wanted).
                DragTool line = LineTool();
                areaStarted = line != null && !(line is BuildTool);
                pressCell = DeckPlacing.CursorCell();
                if (DeckPlacing.Refused)
                {
                    DeckHaptics.Double();
                }
                return false;
            }
            if (swallowLeftUp)
            {
                swallowLeftUp = false;
                return true;
            }
            if (areaStarted)
            {
                areaStarted = false;
                DragTool tool = LineTool();
                // Held while the cursor moved: the release ends the line or box, as with a mouse.
                if (tool != null && tool.dragging && DeckPlacing.CursorCell() == pressCell)
                {
                    areaWaitsForConfirm = true;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The active tool when it draws a line or box: an area tool's box (dig, mop, cancel...), a building's line (the
        /// game's brush, held A only) or a pipe's or wire's path (two presses or held A).
        /// </summary>
        private static DragTool LineTool()
        {
            InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
            return tool is BuildTool || tool is BaseUtilityBuildTool || tool is DragTool box && box.GetMode() == DragTool.Mode.Box ? (DragTool)tool : null;
        }

        /// <summary>A held bumper gives the game one zoom step this often (the game eases the camera between steps).</summary>
        private const float ZoomRepeatSeconds = 0.15f;
        private static global::Action bumper = global::Action.NumActions;
        private static bool bumperSteps;
        private static bool bumperZooms;
        private static float nextZoom;

        /// <summary>
        /// L1 / R1 in the world: a tap is one zoom step (the press reaches the game at once), a hold zooms on for as long as
        /// it is held. While placing or with an area tool that has a filter or a priority, a tap steps that instead, and
        /// only a hold zooms. True when the event is taken.
        /// </summary>
        private static bool Bumper(global::Action action, bool down)
        {
            if (action != global::Action.ZoomIn && action != global::Action.ZoomOut)
            {
                return false;
            }
            if (down)
            {
                bumper = action;
                bumperSteps = DeckPlacing.WantsBumpers;
                bumperZooms = false;
                nextZoom = Time.unscaledTime + HoldSeconds;
                return bumperSteps;
            }
            if (bumper != action)
            {
                return false;
            }
            bumper = global::Action.NumActions;
            if (!bumperSteps || bumperZooms)
            {
                return false;
            }
            DeckPlacing.Bumper(action == global::Action.ZoomIn);
            return true;
        }

        /// <summary>With something selected and nothing in hand, a D-pad press goes into its settings (Settings focus).</summary>
        private static bool IntoSettings(global::Action action, bool down)
        {
            if (!down || !IsMenuButton(action) || mode != null || !Options.Instance.SteamDeckPanels || !Hud.DeckHud.Shown
                || !Hud.DeckHud.Selected || DeckPlacing.InHand || Hud.DeckHud.ScreenOpen || ModalScreens.AnyShown())
            {
                return false;
            }
            DeckFocus.Enter();
            return true;
        }

        /// <summary>L4 (Copy Building) is timed with the compact interface: a tap copies, a hold starts Copy Settings.</summary>
        private static bool CopyButton(global::Action action, bool down)
        {
            if (action != global::Action.CopyBuilding || !Hud.DeckHud.Shown)
            {
                return false;
            }
            if (down)
            {
                if (mode != null || ModalScreens.AnyShown())
                {
                    return false;
                }
                held = action;
                heldSince = Time.unscaledTime;
                return true;
            }
            if (held != action)
            {
                return false;
            }
            held = global::Action.NumActions;
            Tapped(action);
            return true;
        }

        private static readonly ObjectLayer[] CopyLayers =
        {
            ObjectLayer.Building, ObjectLayer.FoundationTile, ObjectLayer.Backwall, ObjectLayer.Wire, ObjectLayer.LiquidConduit,
            ObjectLayer.GasConduit, ObjectLayer.SolidConduit, ObjectLayer.LogicWire,
        };

        /// <summary>The building under the cursor, else the one selected, or null.</summary>
        private static Building CopySource()
        {
            KSelectable hover = SelectTool.Instance != null ? SelectTool.Instance.hover : null;
            Building building = hover != null ? hover.GetComponent<Building>() : null;
            int cell = DeckPlacing.CursorCell();
            if (building == null && Grid.IsValidCell(cell))
            {
                foreach (ObjectLayer layer in CopyLayers)
                {
                    GameObject go = Grid.Objects[cell, (int)layer];
                    building = go != null ? go.GetComponent<Building>() : null;
                    if (building != null)
                    {
                        break;
                    }
                }
            }
            if (building == null && SelectTool.Instance != null && SelectTool.Instance.selected != null)
            {
                building = SelectTool.Instance.selected.GetComponent<Building>();
            }
            return building != null && building.Def != null ? building : null;
        }

        /// <summary>L4 tap: a copy of the building under the cursor, else of the one selected, else the game's own copy.</summary>
        private static void CopyBuilding()
        {
            Building source = CopySource();
            if (source == null || PlanScreen.Instance == null)
            {
                Replay(global::Action.CopyBuilding);
                return;
            }
            if (SelectTool.Instance != null && SelectTool.Instance.selected != null)
            {
                SelectTool.Instance.Select(null, true);
            }
            PlanScreen.Instance.CopyBuildingOrder(source);
            BuildWheel.RefuseUnplaceable();
        }

        /// <summary>L4 hold: the game's Copy Settings from the building under the cursor, else the one selected.</summary>
        private static bool CopySettings()
        {
            Building source = CopySource();
            if (source == null || source.GetComponent<CopyBuildingSettings>() == null || CopySettingsTool.Instance == null)
            {
                DeckWheels.PlaySound("Negative");
                return true;
            }
            CopySettingsTool.Instance.SetSourceObject(source.gameObject);
            PlayerController.Instance.ActivateTool(CopySettingsTool.Instance);
            return true;
        }

        /// <summary>
        /// R5 held: the Actions of what is selected, else of what is under the cursor (selected first), else the cell's
        /// ring (its element's Codex entry, Pin).
        /// </summary>
        private static bool ActionsHeld()
        {
            if (!Hud.DeckHud.Shown || !WheelAllowed(false))
            {
                return true;
            }
            ActionsWheel wheel = ActionsWheel.ForSelection(global::Action.ManageDiagnostics, false)
                ?? ActionsWheel.UnderCursor(global::Action.ManageDiagnostics, false);
            if (wheel != null)
            {
                Open(wheel);
            }
            return true;
        }

        /// <summary>
        /// A corner button touched: a tap does what the button's tap does, a hold opens its wheel, left open for the finger
        /// to pick from (the button's own hold closes it on release).
        /// </summary>
        internal static void Touched(global::Action action, bool held)
        {
            if (mode != null)
            {
                return;
            }
            // Touched before any button was pressed: the game's own controller carries the replayed press.
            if (pad == null)
            {
                pad = Global.GetInputManager()?.GetDefaultController();
                if (pad == null)
                {
                    return;
                }
            }
            if (!held)
            {
                Tapped(action);
            }
            else if (WheelAllowed(false) && DeckWheels.ForButton(action, tapped: true) is IDeckMode wheel)
            {
                Open(wheel);
            }
        }

        /// <summary>A short press of a button the mod times: what the tap does.</summary>
        private static void Tapped(global::Action action)
        {
            switch (action)
            {
                case global::Action.BuildingCancel:
                    // Y tap: the last building in hand at once (its skin too; a selection closes first), or the last
                    // building selected in the world, with its materials. With a tool or a building in hand, or nothing
                    // built yet: the Build wheel.
                    if (PlanScreen.Instance == null || !WheelAllowed(false))
                    {
                        return;
                    }
                    BuildingDef last = DeckWheels.LastShown();
                    if (last != null && !Placing() && Hud.DeckHud.ToolInHand == null)
                    {
                        if (SelectTool.Instance != null && SelectTool.Instance.selected != null)
                        {
                            SelectTool.Instance.Select(null, true);
                        }
                        Building from = DeckWheels.SourceFor(last);
                        if (from != null)
                        {
                            PlanScreen.Instance.CopyBuildingOrder(from);
                        }
                        else
                        {
                            PlanScreen.Instance.CopyBuildingOrder(last, DeckWheels.Facade(last));
                        }
                        BuildWheel.RefuseUnplaceable();
                    }
                    else if (DeckWheels.ForButton(action, tapped: true) is IDeckMode wheel)
                    {
                        Open(wheel);
                    }
                    return;
                case global::Action.ManageDiagnostics:
                    if (Hud.DeckHud.Shown && !ModalScreens.AnyShown())
                    {
                        // L2 (R5 in Klei's layout) tap: the Actions of what is selected; an open colony panel closes.
                        ActionsWheel actions = Hud.DeckHud.Selected && !(mode is WheelMode) ? ActionsWheel.ForSelection(action, true) : null;
                        if (actions != null)
                        {
                            Open(actions);
                        }
                        else if (Hud.DeckColonyPanel.IsOpen)
                        {
                            Open(null);
                        }
                    }
                    return;
                case global::Action.CopyBuilding:
                    CopyBuilding();
                    return;
                case global::Action.Overlay1:
                case global::Action.RotateBuilding:
                    if (Hud.DeckHud.Shown && action == OverlayButton && !(action == global::Action.RotateBuilding && Turns()))
                    {
                        Hud.DeckOverlays.Tap();
                        return;
                    }
                    break;
            }
            Replay(action);
        }

        /// <summary>View held: one speed up from the current one once the hold is seen (running again if paused), then one more step at this pace while it stays down, up to 3.</summary>
        private const float SpeedStepSeconds = 0.6f;
        private static bool speedStepping;
        private static float nextSpeedStep;

        /// <summary>
        /// Sets the speed (0 slow, 2 fast) as the game's speed buttons do, with their sound; a paused game runs again.
        /// Above the top speed nothing changes: the climb stays there until View is released.
        /// </summary>
        private static void SetSpeed(int speed)
        {
            SpeedControlScreen speeds = SpeedControlScreen.Instance;
            if (speeds == null || speed > 2)
            {
                return;
            }
            if (speeds.IsPaused)
            {
                speeds.Unpause(false);
            }
            speeds.PlaySpeedChangeSound(speed + 1);
            speeds.SetSpeed(speed);
            speeds.OnSpeedChange();
        }

        /// <summary>A button the mod times was held: its wheel or list opens; true when something did.</summary>
        private static bool HeldLong(global::Action action)
        {
            switch (action)
            {
                case global::Action.TogglePause:
                    SpeedControlScreen speeds = SpeedControlScreen.Instance;
                    int current = speeds != null ? speeds.GetSpeed() : 0;
                    SetSpeed(Mathf.Min(current + 1, 2));
                    speedStepping = true;
                    nextSpeedStep = Time.unscaledTime + SpeedStepSeconds;
                    return true;
                case global::Action.ManageDiagnostics:
                    return ActionsHeld();
                case global::Action.CopyBuilding:
                    return CopySettings();
            }
            IDeckMode wheel = WheelAllowed(IsMenuButton(action)) ? DeckWheels.ForButton(action) : null;
            if (wheel == null)
            {
                return false;
            }
            Open(wheel);
            return true;
        }

        private const float PushedLimit = 0.6f;
        private const float PushedGrace = 0.15f;
        private static float cameraPushedAt = -10f;

        /// <summary>The camera stick is pushed hard, or was a moment ago: a click of it is an accident.</summary>
        private static bool CameraPushed()
        {
            return CameraStick().magnitude > PushedLimit || Time.unscaledTime - cameraPushedAt < PushedGrace;
        }

        private static bool backDown, backFired;
        private static float backSince;

        public static void Tick()
        {
            if (CameraStick().magnitude > PushedLimit)
            {
                cameraPushedAt = Time.unscaledTime;
            }
            if (backDown && !backFired && !Hud.DeckControls.IsOpen && Time.unscaledTime - backSince >= HoldSeconds)
            {
                backFired = true;
                BackToWorld();
            }
            if (held != global::Action.NumActions && (mode == null || IsTimedButton(held)) && Time.unscaledTime - heldSince >= HoldSeconds)
            {
                global::Action action = held;
                held = global::Action.NumActions;
                if (!HeldLong(action) && pad != null)
                {
                    Replay(action);
                }
            }
            if (speedStepping && Time.unscaledTime >= nextSpeedStep)
            {
                if (pad == null || !pad.mActionState[(int)global::Action.TogglePause])
                {
                    speedStepping = false;
                }
                else
                {
                    nextSpeedStep += SpeedStepSeconds;
                    SetSpeed(SpeedControlScreen.Instance != null ? SpeedControlScreen.Instance.GetSpeed() + 1 : 3);
                }
            }
            if (bumper != global::Action.NumActions && Time.unscaledTime >= nextZoom && pad != null)
            {
                if (!pad.mActionState[(int)bumper] || mode != null)
                {
                    bumper = global::Action.NumActions;
                }
                else
                {
                    bumperZooms = true;
                    nextZoom = Mathf.Max(nextZoom + ZoomRepeatSeconds, Time.unscaledTime);
                    pad.mEvents.Add(new KButtonEvent(pad, InputEventType.KeyDown, bumper));
                }
            }
            if (areaWaitsForConfirm)
            {
                DragTool tool = LineTool();
                if (tool == null || !tool.dragging)
                {
                    // Cancelled (B, another tool): the game still owes the first press its release.
                    areaWaitsForConfirm = false;
                    pad?.mEvents.Add(new KButtonEvent(pad, InputEventType.KeyUp, global::Action.MouseLeft));
                }
            }
            if (mode != null && !WheelAllowed(mode is ScreensWheel))
            {
                // A dialog or the pause menu came up over the wheel.
                Open(null);
            }
            mode?.Tick(mode is WheelMode ? AimStick() : Stick());
            ReleaseStuckClick();
        }

        /// <summary>Longer than a frame's gap between a release and the cursor receiving it.</summary>
        private const float StuckAfter = 0.25f;
        private static UnityEngine.EventSystems.VirtualInputModule cursorModule;
        private static float leftUpAt = -10f;

        /// <summary>
        /// The game's virtual cursor takes a press of A only after it saw the previous release, and a drag stops its clicks
        /// until the drag's release: a release that never reached it (swallowed while a wheel or panel opened, a colony
        /// left mid-drag) leaves every button unclickable until the touch screen switches input modes. With A up and no
        /// two-press area waiting, the cursor is told A is up.
        /// </summary>
        private static void ReleaseStuckClick()
        {
            if (areaWaitsForConfirm || pad != null && pad.mActionState[(int)global::Action.MouseLeft] || Time.unscaledTime - leftUpAt < StuckAfter)
            {
                return;
            }
            if (cursorModule == null)
            {
                UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
                cursorModule = events != null ? events.GetComponent<UnityEngine.EventSystems.VirtualInputModule>() : null;
                if (cursorModule == null)
                {
                    return;
                }
            }
            if (cursorModule.conButtonStates.affirmativeDown || cursorModule.mouseMovementOnly)
            {
                cursorModule.conButtonStates.affirmativeDown = false;
                cursorModule.conButtonStates.affirmativeHoldTime = 0f;
                cursorModule.leftFirstClick = false;
                cursorModule.mouseMovementOnly = false;
            }
        }

        /// <summary>Switches to another mode (null closes the open one).</summary>
        public static void Open(IDeckMode next)
        {
            IDeckMode previous = mode;
            mode = next;
            if (previous != null && previous != next)
            {
                previous.Close();
                if (next == null && pad != null)
                {
                    // The buttons the mode used are still down: their releases must not reach the game alone.
                    foreach (global::Action button in modeButtons)
                    {
                        swallowUp[(int)button] = pad.mActionState[(int)button];
                    }
                }
            }
        }

        /// <summary>
        /// Hold B: back to the world in one go: closes the wheel or panel, the management screen, drops the building or
        /// tool and deselects (the overlay stays). A firm pulse when that went past the press's own step.
        /// </summary>
        private static void BackToWorld()
        {
            int steps = 0;
            if (mode != null)
            {
                Open(null);
                steps++;
            }
            ManagementMenu menu = ManagementMenu.Instance;
            if (menu != null && menu.activeScreen != null)
            {
                menu.CloseAll();
                steps++;
            }
            PlayerController player = PlayerController.Instance;
            if (player != null && player.ActiveTool != null && !(player.ActiveTool is SelectTool))
            {
                SelectTool.Instance.Activate();
                steps++;
            }
            if (SelectTool.Instance != null && SelectTool.Instance.selected != null)
            {
                SelectTool.Instance.Select(null, true);
                steps++;
            }
            if (steps > 0)
            {
                DeckHaptics.Firm();
            }
        }

        /// <summary>Closes whatever is open and forgets held buttons (leaving a colony, turning the feature off).</summary>
        public static void Close()
        {
            held = global::Action.NumActions;
            bumper = global::Action.NumActions;
            speedStepping = false;
            areaStarted = areaWaitsForConfirm = swallowLeftUp = false;
            backDown = backFired = false;
            Open(null);
            System.Array.Clear(swallowUp, 0, swallowUp.Length);
            pad = null;
            cursorModule = null;
        }

        /// <summary>The cursor stick, in screen directions (y up), summed over the connected controllers.</summary>
        public static Vector2 Stick()
        {
            if (StickOverride.HasValue)
            {
                return StickOverride.Value;
            }
            return Analog(1, flipY: true);
        }

        /// <summary>
        /// A wheel aims with either stick, whichever leans further: a D-pad held by the left thumb leaves the right stick to
        /// aim. A wheel that leaves the cursor free aims with the right stick alone. The camera never pans while a wheel is
        /// open (<see cref="HoldsCamera"/>).
        /// </summary>
        private static Vector2 AimStick()
        {
            Vector2 camera = Vector2.ClampMagnitude(CameraStick(), 1f);
            if (mode != null && !mode.HoldsCursor)
            {
                return camera;
            }
            Vector2 cursor = Stick();
            return camera.sqrMagnitude > cursor.sqrMagnitude ? camera : cursor;
        }

        /// <summary>The camera stick, as the game reads it for panning.</summary>
        public static Vector2 CameraStick()
        {
            if (CameraStickOverride.HasValue)
            {
                return CameraStickOverride.Value;
            }
            return Analog(0, flipY: false);
        }

        private static Vector2 Analog(int index, bool flipY)
        {
            SteamInputInterpreter steam = KInputManager.steamInputInterpreter;
            if (steam == null || !steam.Initialized || steam.controllerDatas == null)
            {
                return Vector2.zero;
            }
            Vector2 sum = Vector2.zero;
            int count = Mathf.Min(steam.m_nInputs, steam.controllerDatas.Length);
            for (int i = 0; i < count; i++)
            {
                SteamInputInterpreter.AnalogData[] analog = steam.controllerDatas[i].analogDatas;
                if (analog != null && analog.Length > index)
                {
                    sum.x += analog[index].x;
                    sum.y += flipY ? -analog[index].y : analog[index].y;
                }
            }
            return sum;
        }
    }
}
