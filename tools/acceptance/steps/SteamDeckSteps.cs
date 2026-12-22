// Steps for the SteamDeck spec (tools/acceptance/SteamDeck.feature): the compact interface and the controller's buttons.
// The harness runs without Steam Input, so the game never makes its own gamepad controller. The steps make one as the
// game does (a KInputController for a gamepad, its events handed to the handlers the keyboard's controller holds, as the
// game's InputModuleSwitch hands them over when a pad takes over) and press buttons through
// KInputController.QueueControllerEvent, the method every Steam Input button goes through and the one the feature
// filters. Buttons are the game's actions in Klei's Steam layout: A = MouseLeft, B = MouseRight, X = Dig,
// Y = BuildingCancel, R4 = RotateBuilding, View = TogglePause, Menu = Escape, D-pad up = ManageSkills. The mod's own layout
// (R2 = Overlay1, L2) exists only under Steam Input: the overlays button here is R4, which the feature uses for the
// overlays when no Steam layout gives R2. What a wheel or page shows is read from the objects it puts on the screen.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using OniTests.Acceptance;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class SteamDeckSteps
    {
        private static KInputController pad;

        private static readonly Dictionary<string, global::Action> Buttons = new Dictionary<string, global::Action>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = global::Action.MouseLeft,
            ["B"] = global::Action.MouseRight,
            ["X"] = global::Action.Dig,
            ["Y"] = global::Action.BuildingCancel,
            ["R4"] = global::Action.RotateBuilding,
            ["View"] = global::Action.TogglePause,
            ["Menu"] = global::Action.Escape,
        };

        private static global::Action Button(string name) =>
            Buttons.TryGetValue(name, out global::Action action) ? action
                : throw new Exception("no controller button " + name + " (known: " + string.Join(", ", Buttons.Keys.ToArray()) + ")");

        private static Transform Overlay => GameScreenManager.Instance.ssOverlayCanvas.transform;

        private static string ActiveTool =>
            PlayerController.Instance != null && PlayerController.Instance.ActiveTool != null ? PlayerController.Instance.ActiveTool.GetType().Name : "none";

        // ---------------------------------------------------------------- the controller

        /// <summary>One button event as Steam Input gives it, then the game's handlers receive it.</summary>
        private static void Send(global::Action action, bool down)
        {
            KInputController controller = Expect.NotNull(pad, "a controller: \"Given the player plays with a controller\" first");
            KInputManager.currentControllerIsGamepad = true;
            int before = controller.mEvents.Count;
            controller.QueueControllerEvent(action, down);
            Expect.That(controller.IsActive(action) == down, "the game dropped the controller's " + action + " (its input has no focus)");
            if (controller.mEvents.Count == before)
            {
                Log(action + (down ? " down" : " up") + ": taken by the feature");
            }
            DispatchPad();
        }

        /// <summary>
        /// Hands the controller's queued events to the game, then lists who took each (a screen, another handler, nobody),
        /// for the failure messages. The game is then put back in mouse mode for drawing: in controller mode a tool's hover
        /// card draws Steam Input's button pictures, which throw without a Steam controller (SteamInputInterpreter
        /// .GetActionSprite, a harness artefact); every event still comes from the gamepad (KButtonEvent.Controller), and
        /// the next one switches the game to controller mode again.
        /// </summary>
        private static void DispatchPad()
        {
            if (pad == null)
            {
                return;
            }
            List<KInputEvent> events = pad.mEvents.ToList();
            KScreenManager screens = KScreenManager.Instance;
            KButtonEvent lastBefore = screens != null ? screens.lastConsumedEvent : null;
            pad.Dispatch();
            foreach (KInputEvent e in events)
            {
                if (e is KButtonEvent b)
                {
                    string who = !b.Consumed ? "taken by nobody"
                        : screens != null && screens.lastConsumedEvent == b && b != lastBefore && screens.lastConsumedEventScreen != null
                            ? "taken by the screen " + screens.lastConsumedEventScreen.GetType().Name
                            : "taken by a handler outside the screens";
                    Log(b.GetAction() + (b.Type == InputEventType.KeyDown ? " down" : " up") + " reached the game: " + who);
                }
            }
            KInputManager.currentControllerIsGamepad = false;
        }

        private static void Log(string line)
        {
            if (!(ScenarioContext.Values.TryGetValue("controller events", out object v) && v is List<string> list))
            {
                ScenarioContext.Values["controller events"] = list = new List<string>();
            }
            list.Add(line);
            ScenarioContext.Note(line);
        }

        /// <summary>The last controller events and the screens on top, for a failure message.</summary>
        private static string InputState()
        {
            var list = ScenarioContext.Values.TryGetValue("controller events", out object v) ? (List<string>)v : new List<string>();
            string events = list.Count == 0 ? "no controller events" : string.Join("; ", list.Skip(Math.Max(0, list.Count - 6)).ToArray());
            List<KScreen> stack = KScreenManager.Instance != null ? KScreenManager.Instance.screenStack : null;
            string top = stack == null ? "?" : string.Join(", ", Enumerable.Range(0, stack.Count).Reverse().Select(i => stack[i])
                .Where(s => s != null && s.IsScreenActive()).Take(5).Select(s => s.GetType().Name + (s.IsModal() ? " (modal)" : "")).ToArray());
            ToolMenu menu = ToolMenu.Instance;
            return " [last events: " + events + "; top screens: " + top + "; tool menu: "
                + (menu != null && menu.currentlySelectedTool != null ? menu.currentlySelectedTool.toolName : "nothing") + "]";
        }

        /// <summary>Frames pass with the controller's events (taps the feature hands back to the game) delivered each frame.</summary>
        private static IEnumerator PadFrames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
                DispatchPad();
            }
        }

        private static IEnumerator PadSeconds(float seconds, Action<float> sample = null)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
                DispatchPad();
                sample?.Invoke(Time.realtimeSinceStartup - start);
            }
        }

        /// <summary>A tap: pressed for one frame, well under the 0.25 s that makes a hold.</summary>
        private static IEnumerator Tap(global::Action action)
        {
            Send(action, true);
            float down = Time.realtimeSinceStartup;
            yield return PadFrames(1);
            float held = Time.realtimeSinceStartup - down;
            if (held >= 0.25f)
            {
                Log("the tap of " + action + " lasted " + held.ToString("0.00") + " s, a hold for the feature (slow frames)");
            }
            Send(action, false);
            yield return PadFrames(3);
        }

        /// <summary>A hold: down for half a second, then let go.</summary>
        private static IEnumerator Hold(global::Action action, float seconds = 0.5f)
        {
            Send(action, true);
            yield return PadSeconds(seconds);
            Send(action, false);
            yield return PadFrames(3);
        }

        /// <summary>Releases what is still down and backs out of what is open, as B does, then gives the input back to the mouse.</summary>
        private static void PutControllerAway()
        {
            if (pad == null)
            {
                return;
            }
            try
            {
                foreach (global::Action action in Buttons.Values.Concat(new[] { global::Action.ManageSkills }))
                {
                    if (pad.IsActive(action))
                    {
                        Send(action, false);
                    }
                }
                // One B per thing open: a closed wheel's view is destroyed only at the end of the frame.
                if (OpenWheel() != null || ControlsPage() != null)
                {
                    Send(global::Action.MouseRight, true);
                    Send(global::Action.MouseRight, false);
                }
            }
            finally
            {
                GameInputManager input = Global.GetInputManager();
                KInputController keyboard = input != null ? input.GetDefaultController() : null;
                KInputManager.currentControllerIsGamepad = false;
                KInputManager.currentController = keyboard;
                KInputManager.prevController = keyboard;
                KInputManager.InputChange.Invoke();
                pad = null;
                OniProbe.VirtualInput.ReleaseMouse();
                if (PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy)
                {
                    PauseScreen.Instance.Show(false);
                }
                if (PlanScreen.Instance != null)
                {
                    PlanScreen.Instance.CloseRecipe();
                }
                ToolMenu.Instance?.ClearSelection();
                if (PlayerController.Instance != null && SelectTool.Instance != null)
                {
                    PlayerController.Instance.ActivateTool(SelectTool.Instance);
                }
                SelectTool.Instance?.Select(null, true);
                Kit.Pause();
            }
        }

        /// <summary>
        /// A gamepad, as the game adds one when Steam reports a controller (GameInputManager.AddGamepadController): its
        /// events go to the handlers the keyboard's controller holds, as InputModuleSwitch hands them over. The game finds
        /// its virtual cursor only once a second controller exists (VirtualInputModule.UpdateModule), which the harness
        /// never has: it is found here as the game would. The harness's mouse is placed so the game keeps its input focus
        /// while the window is in the background.
        /// </summary>
        [Given("the player plays with a controller")]
        public static IEnumerator PlaysWithController()
        {
            ScenarioContext.SetupOnly("connecting a controller");
            GameInputManager input = Expect.NotNull(Global.GetInputManager(), "the game's input manager");
            UnityEngine.EventSystems.EventSystem events = Expect.NotNull(UnityEngine.EventSystems.EventSystem.current, "the event system");
            UnityEngine.EventSystems.VirtualInputModule module = Expect.NotNull(events.GetComponent<UnityEngine.EventSystems.VirtualInputModule>(), "the game's virtual cursor module");
            GameObject cursor = Expect.NotNull(GameObject.Find("VirtualCursor"), "the game's virtual cursor");
            module.m_VirtualCursor = cursor.GetComponent<RectTransform>();
            // The cursor in the middle of the world, away from the compact interface's top bar.
            Vector2 middle = new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (module.m_VirtualCursor != null)
            {
                module.m_VirtualCursor.anchoredPosition = middle;
            }
            KInputManager.virtualCursorPos = new Vector3F(middle.x, middle.y, 0f);
            ScenarioContext.OnCleanup(PutControllerAway);
            if (PlayerController.Instance != null && SelectTool.Instance != null)
            {
                PlayerController.Instance.ActivateTool(SelectTool.Instance);
            }
            Kit.Deselect();
            OniProbe.VirtualInput.MoveTo(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));
            // The game switches back to the mouse when the mouse moves under a pad: it settles before the pad is used.
            yield return Kit.Frames(3);
            pad = new KInputController(true);
            pad.inputHandler = input.GetDefaultController().inputHandler;
            yield return Kit.Frames(2);
        }

        /// <summary>Sets a sub-option of SteamDeck for the scenario, put back after.</summary>
        private static void SetDeckOption(string name, bool value)
        {
            System.Reflection.PropertyInfo p = typeof(Options).GetProperty(name) ?? throw new Exception("no option " + name);
            bool was = (bool)p.GetValue(Options.Instance);
            ScenarioContext.OnCleanup(() =>
            {
                p.SetValue(Options.Instance, was);
                FeatureRegistry.ApplyOptions();
            });
            p.SetValue(Options.Instance, value);
        }

        /// <summary>The game's HUD parts the compact interface takes over, with the scale each has.</summary>
        private static Dictionary<string, Transform> GameHudParts()
        {
            return new Dictionary<string, Transform>
            {
                ["build menu"] = PlanScreen.Instance != null ? PlanScreen.Instance.transform : null,
                ["overlay menu"] = OverlayMenu.Instance != null ? OverlayMenu.Instance.transform : null,
                ["management menu"] = ManagementMenu.Instance != null ? ManagementMenu.Instance.transform : null,
            };
        }

        private static void RememberGameHud()
        {
            if (ScenarioContext.Values.ContainsKey("game HUD scales"))
            {
                return;
            }
            var scales = new Dictionary<string, Vector3>();
            foreach (KeyValuePair<string, Transform> part in GameHudParts())
            {
                Expect.That(part.Value != null, "the game's " + part.Key + " is missing");
                scales[part.Key] = part.Value.localScale;
            }
            ScenarioContext.Values["game HUD scales"] = scales;
        }

        /// <summary>The option "Deck mode on this PC": the feature serves a PC as it serves a Deck. Wheels and the compact interface on.</summary>
        private static IEnumerator DeckModeOn()
        {
            RememberGameHud();
            SetDeckOption("SteamDeckOnPc", true);
            SetDeckOption("SteamDeckHud", true);
            SetDeckOption("SteamDeckWheels", true);
            SetDeckOption("SteamDeckTwoPress", true);
            // The one-time tips would open at the cursor during the presses.
            SetDeckOption("SteamDeckNudges", false);
            FeatureRegistry.ApplyOptions();
            yield return Kit.Frames(5);
        }

        [Given("Deck mode is on for this PC")]
        public static IEnumerator GivenDeckMode()
        {
            ScenarioContext.SetupOnly("turning on Deck mode");
            yield return DeckModeOn();
        }

        [When("the player turns on Deck mode for this PC")]
        public static IEnumerator WhenDeckMode() => DeckModeOn();

        // ---------------------------------------------------------------- pressing buttons

        [When("the player taps {word} on the controller")]
        public static IEnumerator TapButton(string button) => Tap(Button(button));

        [When("the player holds {word} on the controller")]
        public static IEnumerator HoldButton(string button) => Hold(Button(button));

        /// <summary>The wheel opens, the D-pad aims at its top slot, then the button that opened it is let go.</summary>
        [When("the player holds {word} on the controller, aims at the top slot and lets go")]
        public static IEnumerator HoldAimLetGo(string button)
        {
            global::Action action = Button(button);
            Send(action, true);
            yield return PadSeconds(0.5f);
            Expect.That(OpenWheel() != null, "no wheel opened" + InputState());
            yield return Tap(global::Action.ManageSkills);
            Send(action, false);
            yield return PadFrames(3);
        }

        [Then("a tool picked from the Deck's wheel is in hand")]
        public static void WheelToolInHand() =>
            Expect.That(!(PlayerController.Instance.ActiveTool is SelectTool), "no tool is in hand" + InputState());

        [Given("a press on the controller is a hold after {float} seconds")]
        public static void HoldTime(float seconds)
        {
            ScenarioContext.SetupOnly("changing a setting");
            float was = Options.Instance.SteamDeckHoldSeconds;
            ScenarioContext.OnCleanup(() => Options.Instance.SteamDeckHoldSeconds = was);
            Options.Instance.SteamDeckHoldSeconds = seconds;
        }

        [When("the player presses {word} on the controller for {float} seconds")]
        public static IEnumerator PressFor(string button, float seconds) => Hold(Button(button), seconds);

        [When("the player presses up on the D-pad")]
        public static IEnumerator DpadUp()
        {
            yield return Tap(global::Action.ManageSkills);
            Transform wheel = OpenWheel();
            if (wheel != null)
            {
                Log("the wheel shows: " + string.Join(" | ", Kit.Texts(wheel.gameObject).Take(12).ToArray()));
            }
        }

        /// <summary>The speed and pause state sampled every frame while View is held, then a moment after its release.</summary>
        [When("the player holds View on the controller for {int} seconds")]
        public static IEnumerator HoldView(int seconds)
        {
            SpeedControlScreen speeds = Expect.NotNull(SpeedControlScreen.Instance, "the speed controls");
            var seen = new List<KeyValuePair<float, string>>();
            Action<float> sample = t =>
            {
                string now = speeds.IsPaused ? "paused" : "speed " + (speeds.GetSpeed() + 1);
                if (seen.Count == 0 || seen[seen.Count - 1].Value != now)
                {
                    seen.Add(new KeyValuePair<float, string>(t, now));
                }
            };
            sample(0f);
            Send(global::Action.TogglePause, true);
            yield return PadSeconds(seconds, sample);
            Send(global::Action.TogglePause, false);
            yield return PadFrames(5);
            ScenarioContext.Values["speeds while View was held"] = seen;
            ScenarioContext.Values["state after View was let go"] = speeds.IsPaused ? "paused" : "speed " + (speeds.GetSpeed() + 1);
        }

        // ---------------------------------------------------------------- what the controller opens

        /// <summary>The Deck wheel on screen (its view is a layer named GravitasToolkitDeckWheel&lt;kind&gt;), or null.</summary>
        private static Transform OpenWheel()
        {
            if (GameScreenManager.Instance == null)
            {
                return null;
            }
            foreach (Transform child in Overlay)
            {
                if (child != null && child.name.StartsWith("GravitasToolkitDeckWheel", StringComparison.Ordinal) && child.gameObject.activeInHierarchy)
                {
                    return child;
                }
            }
            return null;
        }

        private static string WheelName(Transform wheel) => wheel == null ? "none" : wheel.name.Substring("GravitasToolkitDeckWheel".Length);

        [Then("the Deck's {word} wheel is open")]
        public static IEnumerator WheelIsOpen(string kind)
        {
            yield return PadFrames(2);
            Transform wheel = OpenWheel();
            Expect.That(wheel != null && WheelName(wheel) == kind,
                "the open wheel is " + WheelName(wheel) + "; want " + kind + " (active tool " + ActiveTool + ")" + InputState());
        }

        [Then("no Deck wheel is open")]
        public static void NoWheel()
        {
            Transform wheel = OpenWheel();
            Expect.That(wheel == null, "the " + WheelName(wheel) + " wheel is open" + InputState());
        }

        [Then("the game's Dig tool is not in hand")]
        public static void DigNotInHand() =>
            Expect.That(!(PlayerController.Instance.ActiveTool is DigTool), "the Dig tool is in hand: the game took the held button as its own press" + InputState());

        [Then("the Dig tool is in hand")]
        public static void DigInHand() =>
            Expect.That(PlayerController.Instance.ActiveTool is DigTool, "the tool in hand is " + ActiveTool + "; want DigTool" + InputState());

        [Then("no overlay is on yet")]
        public static void NoOverlayYet()
        {
            HashedString mode = OverlayScreen.Instance.GetMode();
            Expect.That(mode == OverlayModes.None.ID, "the overlay " + mode + " is on");
        }

        /// <summary>A building's build tool, ready to place it: not the missing-materials tool, which places nothing.</summary>
        [Then("a building from the Build wheel is in hand")]
        public static void BuildingInHand()
        {
            InterfaceTool tool = PlayerController.Instance.ActiveTool;
            BuildingDef def = PlanScreen.Instance != null && PlanScreen.Instance.ProductInfoScreen != null ? PlanScreen.Instance.ProductInfoScreen.currentDef : null;
            Expect.That(tool is BuildTool || tool is BaseUtilityBuildTool,
                "the tool in hand is " + ActiveTool + (def != null ? " for " + Names.Plain(def.Name) : "") + "; want a building's build tool" + InputState());
            ScenarioContext.Note("in hand: " + (def != null ? Names.Plain(def.Name) : "?"));
        }

        // ---------------------------------------------------------------- the compact interface

        private static Transform CompactHud() => GameScreenManager.Instance != null ? Overlay.Find("GravitasToolkitDeckHud") : null;

        [Then("the compact Deck interface is up")]
        public static IEnumerator CompactHudUp()
        {
            yield return Wait.Until(() => CompactHud() != null && CompactHud().gameObject.activeInHierarchy, 5f, "the compact Deck interface on the overlay canvas");
        }

        [Then("the compact Deck interface is gone")]
        public static IEnumerator CompactHudGone()
        {
            yield return Wait.Until(() => CompactHud() == null, 5f, "the compact Deck interface removed");
        }

        /// <summary>Scaled to nothing, never turned off: the game's own logic in them keeps running.</summary>
        [Then("the game's build menu, overlay menu and management menu are shrunk away but still running")]
        public static IEnumerator GameHudShrunk()
        {
            yield return Wait.Until(() => GameHudParts().Values.All(t => t != null && t.localScale == Vector3.zero), 5f, "the game's HUD parts shrunk away");
            foreach (KeyValuePair<string, Transform> part in GameHudParts())
            {
                Expect.That(part.Value.gameObject.activeInHierarchy && part.Value.GetComponent<KScreen>() is KScreen s && s.isActiveAndEnabled,
                    "the game's " + part.Key + " is turned off; it must keep running, only shrunk");
            }
        }

        [Then("the game's build menu, overlay menu and management menu are back at their own size")]
        public static IEnumerator GameHudBack()
        {
            var scales = (Dictionary<string, Vector3>)ScenarioContext.Values["game HUD scales"];
            Func<string> what = () => string.Join(", ", GameHudParts().Select(p => p.Key + " " + (p.Value != null ? p.Value.localScale.ToString() : "missing")
                + " (was " + scales[p.Key] + ")").ToArray());
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && !GameHudParts().All(p => p.Value != null && p.Value.localScale == scales[p.Key]))
            {
                yield return null;
            }
            Expect.That(GameHudParts().All(p => p.Value != null && p.Value.localScale == scales[p.Key]), "the game's HUD parts are not back: " + what());
        }

        // ---------------------------------------------------------------- speed

        [Given("the game is paused at speed 1")]
        public static void PausedAtSpeedOne()
        {
            ScenarioContext.SetupOnly("setting the speed");
            SpeedControlScreen speeds = Expect.NotNull(SpeedControlScreen.Instance, "the speed controls");
            int before = speeds.GetSpeed();
            ScenarioContext.OnCleanup(() =>
            {
                if (SpeedControlScreen.Instance != null)
                {
                    SpeedControlScreen.Instance.SetSpeed(before);
                }
                Kit.Pause();
            });
            speeds.SetSpeed(0);
            Kit.Pause();
        }

        /// <summary>
        /// The speeds seen while View was held, in order: each step one up from the one before, at least about 0.6 s
        /// apart (a frame's slack allowed), up to 3, and running there.
        /// </summary>
        [Then("the game sped up one step at a time to speed 3")]
        public static void SpedUpToThree()
        {
            var seen = (List<KeyValuePair<float, string>>)ScenarioContext.Values["speeds while View was held"];
            string all = string.Join(" -> ", seen.Select(s => s.Value + " at " + s.Key.ToString("0.00") + " s").ToArray());
            List<KeyValuePair<float, string>> running = seen.Where(s => s.Value.StartsWith("speed")).ToList();
            Expect.That(running.Count > 0 && running[running.Count - 1].Value == "speed 3", "the game went " + all + "; want it to reach speed 3");
            Expect.That(running[0].Key >= 0.2f, "the game went " + all + "; the first step came before the hold (0.25 s) was seen");
            for (int i = 1; i < running.Count; i++)
            {
                int from = int.Parse(running[i - 1].Value.Substring(6));
                int to = int.Parse(running[i].Value.Substring(6));
                Expect.That(to == from + 1, "the game went " + all + "; want one step at a time");
                Expect.That(running[i].Key - running[i - 1].Key >= 0.45f, "the game went " + all + "; want a step about every 0.6 s");
            }
        }

        [Then("the game still runs at speed 3 after View is let go")]
        public static void StillAtThree()
        {
            string after = (string)ScenarioContext.Values["state after View was let go"];
            Expect.That(after == "speed 3", "after View was let go the game is " + after + "; want speed 3");
        }

        // ---------------------------------------------------------------- the game's message window

        /// <summary>
        /// A story message opened in its window, as a click on its notification does (NotificationScreen.ShowMessage):
        /// the window and the message's own dialog from the screen's prefabs.
        /// </summary>
        [Given("a story message is open on screen")]
        public static IEnumerator MessageOpen()
        {
            ScenarioContext.SetupOnly("opening a message");
            NotificationScreen screen = Expect.NotNull(NotificationScreen.Instance, "the notification screen");
            Message message = new GenericMessage("Acceptance message", "A message for the acceptance run.", "");
            MessageDialog prefab = Expect.NotNull(screen.dialogPrefabs.FirstOrDefault(d => d != null && d.CanDisplay(message)), "a dialog for a story message");
            if (screen.messageDialog != null)
            {
                UnityEngine.Object.Destroy(screen.messageDialog.gameObject);
            }
            GameObject canvas = GameScreenManager.Instance.ssOverlayCanvas.gameObject;
            MessageDialogFrame frame = Util.KInstantiateUI<MessageDialogFrame>(ScreenPrefabs.Instance.MessageDialogFrame.gameObject, canvas);
            MessageDialog dialog = Util.KInstantiateUI<MessageDialog>(prefab.gameObject, canvas);
            frame.SetMessage(dialog, message);
            frame.Show();
            screen.messageDialog = frame;
            ScenarioContext.OnCleanup(() =>
            {
                if (frame != null)
                {
                    UnityEngine.Object.Destroy(frame.gameObject);
                }
                if (dialog != null)
                {
                    UnityEngine.Object.Destroy(dialog.gameObject);
                }
                if (NotificationScreen.Instance != null && NotificationScreen.Instance.messageDialog == frame)
                {
                    NotificationScreen.Instance.messageDialog = null;
                }
            });
            ScenarioContext.Values["the message window"] = frame;
            // The window hooks its close button up when it activates (KScreen.OnSpawn, a frame later), as the game's does before a player can reach it.
            yield return Wait.Until(() => frame != null && frame.isActiveAndEnabled && frame.IsActive(), 5f, "the message window shown and active");
            yield return Kit.Frames(3);
        }

        [Then("the story message has closed")]
        public static IEnumerator MessageClosed()
        {
            var frame = (MessageDialogFrame)ScenarioContext.Values["the message window"];
            float until = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < until && frame != null)
            {
                yield return PadFrames(1);
            }
            VideoScreen video = VideoScreen.Instance;
            Expect.That(frame == null, "the message window is still open (its close button "
                + (frame.closeButton == null ? "missing" : frame.closeButton.isInteractable ? "can be clicked" : "cannot be clicked")
                + "; a video screen " + (video == null ? "absent" : video.isActiveAndEnabled ? "shown" : "hidden") + ")" + InputState());
        }

        // ---------------------------------------------------------------- the long press on a switch

        /// <summary>
        /// A on a switch, held still: the cursor (the game's virtual cursor, and the harness's mouse that holds the game's
        /// focus) placed on the switch first, with the mouse moved while the game is in mouse mode, as moving it under a
        /// pad switches the game back to the mouse.
        /// </summary>
        [When("the player keeps A pressed over the {building}")]
        public static IEnumerator KeepsAPressed(BuildingDef def)
        {
            GameObject go = ScenarioContext.Get("the " + Names.Plain(def.Name));
            Switch sw = Expect.NotNull(go.GetComponent<Switch>(), "a switch in the " + Names.Plain(def.Name));
            ScenarioContext.Values["the switch was on"] = sw.IsSwitchedOn;
            Kit.Deselect();
            Kit.Focus(go);
            yield return PadFrames(5);
            Vector3 screen = Kit.ScreenOf(Grid.CellToPosCCC(Grid.PosToCell(go), Grid.SceneLayer.Move));
            KInputManager.currentControllerIsGamepad = false;
            OniProbe.VirtualInput.MoveTo(screen);
            yield return Kit.Frames(3);
            UnityEngine.EventSystems.VirtualInputModule module = UnityEngine.EventSystems.EventSystem.current.GetComponent<UnityEngine.EventSystems.VirtualInputModule>();
            if (module != null && module.m_VirtualCursor != null)
            {
                module.m_VirtualCursor.anchoredPosition = new Vector2(screen.x, screen.y);
            }
            KInputManager.virtualCursorPos = new Vector3F(screen.x, screen.y, 0f);
            SelectTool select = SelectTool.Instance;
            Log("before A: select tool " + (select != null && select.hasFocus ? "has" : "lacks") + " the world's focus; under the cursor: "
                + (select != null && select.hover != null ? select.hover.GetProperName() : "nothing"));
            yield return Hold(global::Action.MouseLeft, 0.8f);
            Log("after A: selected " + (Kit.Selected != null ? Kit.Selected.GetProperName() : "nothing") + "; the switch is " + (sw.IsSwitchedOn ? "on" : "off")
                + (sw.IsSwitchedOn == (bool)ScenarioContext.Values["the switch was on"] ? "" : " (flipped)"));
        }

        // ---------------------------------------------------------------- the pause menu

        [Then("the pause menu is open")]
        public static IEnumerator PauseMenuOpen()
        {
            yield return Wait.Until(() => PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy && PauseScreen.Instance.IsScreenActive(),
                3f, "the pause menu shown (active tool " + ActiveTool + ")" + InputState());
        }

        [Then("the pause menu is closed")]
        public static IEnumerator PauseMenuClosed()
        {
            yield return Wait.Until(() => PauseScreen.Instance == null || !PauseScreen.Instance.gameObject.activeInHierarchy, 3f, "the pause menu closed");
        }

        private static KButton PauseRow(string text)
        {
            GameObject[] rows = PauseScreen.Instance != null ? PauseScreen.Instance.buttonObjects : null;
            if (rows == null)
            {
                return null;
            }
            foreach (GameObject row in rows)
            {
                if (row != null && row.GetComponentsInChildren<LocText>(true).Any(t => OniProbe.Ui.StripTags(t.text).Trim() == text))
                {
                    return row.GetComponent<KButton>();
                }
            }
            return null;
        }

        private static string PauseRows()
        {
            GameObject[] rows = PauseScreen.Instance != null ? PauseScreen.Instance.buttonObjects : null;
            return rows == null ? "none" : string.Join(" | ", rows.Where(r => r != null)
                .Select(r => string.Join("/", r.GetComponentsInChildren<LocText>(true).Select(t => OniProbe.Ui.StripTags(t.text).Trim()).Where(t => t.Length > 0).ToArray())).ToArray());
        }

        [Then("the pause menu lists the row {string}")]
        public static void PauseMenuOffers(string text) =>
            Expect.That(PauseRow(text) != null, "the pause menu's rows are " + PauseRows() + "; want " + text);

        /// <summary>A click on the row's button, as the game's own button click does (KButton.SignalClick).</summary>
        [When("the player picks {string} in the pause menu")]
        public static IEnumerator PicksInPauseMenu(string text)
        {
            KButton row = Expect.NotNull(PauseRow(text), "a row " + text + " in the pause menu (rows: " + PauseRows() + ")");
            row.SignalClick(KKeyCode.Mouse0);
            yield return PadFrames(3);
        }

        private static Transform ControlsPage()
        {
            Transform parent = PauseScreen.Instance != null && PauseScreen.Instance.transform.parent != null ? PauseScreen.Instance.transform.parent : null;
            Transform page = parent != null ? parent.Find("GravitasToolkitDeckControls") : null;
            if (page == null && GameScreenManager.Instance != null)
            {
                page = Overlay.Find("GravitasToolkitDeckControls");
            }
            return page != null && page.gameObject.activeInHierarchy ? page : null;
        }

        [Then("the Deck controls page is open")]
        public static IEnumerator ControlsPageOpen()
        {
            yield return Wait.Until(() => ControlsPage() != null, 3f, "the Deck controls page shown");
            List<string> texts = Kit.Texts(ControlsPage().gameObject);
            Expect.That(texts.Count > 3, "the Deck controls page shows " + (texts.Count == 0 ? "no text" : string.Join(" | ", texts.ToArray())));
        }
    }
}
