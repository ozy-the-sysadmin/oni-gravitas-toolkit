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

        /// <summary>Adds what the buttons do to the hint bar (<see cref="DeckHints.Add"/>).</summary>
        void Hints();

        void Close();
    }

    /// <summary>
    /// Filters the controller's events before the game sees them: tells a tap of the three wheel buttons from a hold,
    /// gives an open wheel the buttons it uses, and turns the area tools' hold into two presses.
    /// Every event updates the controller's button state, swallowed or not, so the game's polling does not repeat it.
    /// </summary>
    internal static class DeckInput
    {
        private const float HoldSeconds = 0.25f;

        private static KInputController pad;
        private static global::Action held = global::Action.NumActions;
        private static float heldSince;
        private static IDeckMode mode;

        private static readonly bool[] swallowUp = new bool[(int)global::Action.NumActions + 1];
        private static readonly global::Action[] modeButtons =
        {
            global::Action.MouseLeft, global::Action.MouseRight, global::Action.ZoomIn, global::Action.ZoomOut,
            global::Action.CopyBuilding, global::Action.Dig, global::Action.RotateBuilding,
            global::Action.ManageSkills, global::Action.ManageResearch, global::Action.ManageStarmap, global::Action.ManagePriorities,
        };

        private static bool areaStarted;
        private static bool areaWaitsForConfirm;
        private static bool swallowLeftUp;

        /// <summary>Test entry: the cursor stick as the wheels read it (null = the controller's).</summary>
        internal static Vector2? StickOverride { get; set; }

        /// <summary>A wheel or grid is open: the cursor and camera do not move.</summary>
        public static bool HoldsCursor => mode != null;

        public static IDeckMode Mode => mode;

        /// <summary>The wheel button being held before its wheel opens, or NumActions.</summary>
        public static global::Action Held => held;

        /// <summary>The first press of a two-press area tool was made; the next one confirms.</summary>
        public static bool AreaWaitsForConfirm => areaWaitsForConfirm;

        /// <summary>
        /// The actions whose hold opens a wheel, whichever button Steam's layout sends them from (the default Deck layout:
        /// an upper back button for Copy Building and Rotate, X for Dig): Copy Building builds, Dig tools, Rotate
        /// overlays, any D-pad direction (Skills, Research, Starmap, Priorities) the management
        /// screens. Rotate is left to the game while a building is being placed, where it rotates.
        /// </summary>
        public static bool IsWheelButton(global::Action action)
        {
            switch (action)
            {
                case global::Action.CopyBuilding:
                case global::Action.Dig:
                case global::Action.ManageSkills:
                case global::Action.ManageResearch:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                    return true;
                case global::Action.RotateBuilding:
                    return !Placing();
                default:
                    return false;
            }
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
            // Set before routing: a mode that closes on this event reads which buttons are still down.
            controller.mActionState[(int)action] = down;
            bool swallow = Route(action, down);
            if (swallow)
            {
                KInputManager.SetUserActive();
            }
            return swallow;
        }

        private static bool Route(global::Action action, bool down)
        {
            if (!down && swallowUp[(int)action])
            {
                swallowUp[(int)action] = false;
                return true;
            }
            if (DeckMainMenu.OnButton(action, down))
            {
                return true;
            }
            if (mode != null)
            {
                if (mode.OnButton(action, down))
                {
                    return true;
                }
                if (down && action != global::Action.AnalogCamera && action != global::Action.AnalogCursor)
                {
                    Open(null);
                }
                return false;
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
                    Replay(action);
                    return true;
                }
            }
            if (action == global::Action.MouseLeft && Options.Instance.SteamDeckTwoPress)
            {
                return TwoPress(down);
            }
            return false;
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
                areaStarted = AreaTool() != null;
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
                DragTool tool = AreaTool();
                if (tool != null && tool.dragging)
                {
                    areaWaitsForConfirm = true;
                    return true;
                }
            }
            return false;
        }

        /// <summary>The active tool when it is an area tool drawn as a box (dig, mop, sweep, cancel...).</summary>
        private static DragTool AreaTool()
        {
            InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
            return tool is DragTool drag && !(tool is BuildTool) && drag.GetMode() == DragTool.Mode.Box ? drag : null;
        }

        public static void Tick()
        {
            if (held != global::Action.NumActions && mode == null && Time.unscaledTime - heldSince >= HoldSeconds)
            {
                global::Action action = held;
                held = global::Action.NumActions;
                IDeckMode wheel = WheelAllowed(IsMenuButton(action)) ? DeckWheels.ForButton(action) : null;
                if (wheel != null)
                {
                    Open(wheel);
                }
                else if (pad != null)
                {
                    Replay(action);
                }
            }
            if (areaWaitsForConfirm)
            {
                DragTool tool = AreaTool();
                if (tool == null || !tool.dragging)
                {
                    // Cancelled (B, another tool): the game still owes the first press its release.
                    areaWaitsForConfirm = false;
                    pad?.mEvents.Add(new KButtonEvent(pad, InputEventType.KeyUp, global::Action.MouseLeft));
                }
            }
            if (mode != null && !WheelAllowed(mode is MenuWheel))
            {
                // A dialog or the pause menu came up over the wheel.
                Open(null);
            }
            mode?.Tick(Stick());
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
            DeckHints.Refresh();
        }

        /// <summary>Closes whatever is open and forgets held buttons (leaving a colony, turning the feature off).</summary>
        public static void Close()
        {
            held = global::Action.NumActions;
            areaStarted = areaWaitsForConfirm = swallowLeftUp = false;
            Open(null);
            System.Array.Clear(swallowUp, 0, swallowUp.Length);
            pad = null;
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

        /// <summary>The camera stick, as the game reads it for panning.</summary>
        public static Vector2 CameraStick()
        {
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
