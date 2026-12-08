// GravitasToolkit SteamDeck. There is no Steam Input under Moono, so the test makes its own gamepad controller, hands its
// events to the game's input handlers, and presses buttons through KInputController.QueueControllerEvent, the method
// every Steam Input button goes through. The machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: a tap of Dig still digs; holding Dig opens the tool wheel, the stick picks, the release chooses; the bumpers
// set the priority and B closes; area tools take two presses (and a cancel releases the first); holding Rotate (R5)
// shows the overlay wheel (not while placing, where it rotates); a D-pad hold opens the management screens and a tap
// still opens its own; the build wheel opens a category grid that places a building, which the recent wheel then lists; off, or
// not on a Deck, a hold is the game's own press; the Deck interface size replaces the game's and gives it back; R5 opens no
// colony panel while a modal screen (the pause menu) is open, and no wheel opens there (a D-pad hold over Priorities still opens the
// screens' wheel, Rotate there does not; a wheel open when the pause menu comes up closes); controller glyphs come from a
// repaired sheet that draws each glyph (the game's draws the first one for every index).
// arg: "" = all checks; "shot:tools" | "shot:build" | "shot:grid" | "shot:area" = leave that open for a screenshot
// (then run with "close").
using System.Collections;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class SteamDeckTest
    {
        private static KInputController pad;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SteamDeck", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("SteamDeck");
            if (!r.Require(feature != null && feature.Active, "feature is active",
                feature == null ? "not registered" : "wanted=" + feature.Wanted + " broken=" + feature.Broken))
            {
                r.Summary();
                yield break;
            }
            SteamDeck.ForceDeck(true);
            SetOpt("SteamDeckWheels=true", null);
            SetOpt("SteamDeckTwoPress=true", null);
            if (!r.Require(PrepareVirtualCursor(), "the game's virtual cursor found"))
            {
                r.Summary();
                yield break;
            }
            pad = new KInputController(true);
            pad.inputHandler = Global.GetInputManager().GetDefaultController().inputHandler;
            Kit.Pause();
            if (arg == "close")
            {
                Restore();
                r.Summary();
                yield break;
            }
            if (arg.StartsWith("shot:"))
            {
                yield return Shot(arg.Substring(5), r);
                r.Summary();
                yield break;
            }
            yield return TapAndToolWheel(r);
            yield return AreaTwoPress(r);
            yield return OverlayWheel(r);
            yield return MenuWheel(r);
            yield return BuildWheel(r);
            yield return OffAndNotDeck(r);
            yield return InterfaceSize(r);
            yield return ModalHidesBar(r);
            yield return NoWheelOverScreens(r);
            yield return GlyphSheet(r);
            Restore();
            r.Summary();
        }

        /// <summary>
        /// The game finds its virtual cursor only once a second controller exists (VirtualInputModule.UpdateModule), which
        /// the harness never has; switching to the gamepad without it throws in ActivateModule. Done here as the game would.
        /// </summary>
        private static bool PrepareVirtualCursor()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            UnityEngine.EventSystems.VirtualInputModule module = events != null ? events.GetComponent<UnityEngine.EventSystems.VirtualInputModule>() : null;
            GameObject cursor = GameObject.Find("VirtualCursor");
            if (module == null || cursor == null)
            {
                return false;
            }
            module.m_VirtualCursor = cursor.GetComponent<RectTransform>();
            return module.m_VirtualCursor != null;
        }

        private static void Restore()
        {
            DeckInput.Close();
            DeckInput.StickOverride = null;
            SteamDeck.ForceDeck(null);
            SetOpt("SteamDeck=true", null);
            SetOpt("SteamDeckUiSize=Large", null);
            KInputManager.currentControllerIsGamepad = false;
            ToolMenu.Instance.ClearSelection();
            SelectTool.Instance.Activate();
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
        }

        /// <summary>One button event through the gamepad path. The background harness disables the game's screen input;
        /// it is let through for the test's own events so the game's menus answer as they do for a player.</summary>
        private static IEnumerator Press(global::Action action, bool down)
        {
            KInputManager.currentControllerIsGamepad = true;
            bool disabled = KScreenManager.inputDisabled;
            KScreenManager.inputDisabled = false;
            try
            {
                pad.QueueControllerEvent(action, down);
                pad.Dispatch();
            }
            finally
            {
                KScreenManager.inputDisabled = disabled;
            }
            yield return Kit.Frames(2);
            KInputManager.currentControllerIsGamepad = true;
            yield return Kit.Frames(1);
        }

        private static IEnumerator Tap(global::Action action)
        {
            yield return Press(action, true);
            yield return Press(action, false);
        }

        private static IEnumerator Hold(global::Action action)
        {
            yield return Press(action, true);
            yield return Kit.RealSeconds(0.4f);
            KInputManager.currentControllerIsGamepad = true;
            yield return Kit.Frames(2);
        }

        /// <summary>Leans the stick toward slice <paramref name="index"/> of <paramref name="count"/> (clockwise from the top).</summary>
        private static IEnumerator Steer(int index, int count)
        {
            float a = index * 2f * Mathf.PI / count;
            DeckInput.StickOverride = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            yield return Kit.Frames(3);
            DeckInput.StickOverride = Vector2.zero;
            yield return Kit.Frames(1);
        }

        /// <summary>Leans the stick toward a wheel's slot (whatever its angle).</summary>
        private static IEnumerator SteerTo(WheelMode wheel, int index)
        {
            float a = wheel.View.AngleOf(index) * Mathf.Deg2Rad;
            DeckInput.StickOverride = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            yield return Kit.Frames(3);
            DeckInput.StickOverride = Vector2.zero;
            yield return Kit.Frames(1);
        }

        private static int SlotOf(WheelMode wheel, System.Func<WheelItem, bool> match)
        {
            var items = wheel.View.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (match(items[i]))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>A screen point on the map with no UI over it (the game ignores clicks on UI), searched on a grid.</summary>
        private static Vector3 FreeSpot()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            for (float fy = 0.3f; fy <= 0.7f; fy += 0.05f)
            {
                for (float fx = 0.25f; fx <= 0.6f; fx += 0.05f)
                {
                    Vector3 p = new Vector3(Screen.width * fx, Screen.height * fy, 0f);
                    Vector3 q = new Vector3(p.x + 60f, p.y - 40f, 0f);
                    hits.Clear();
                    events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = p }, hits);
                    int first = hits.Count;
                    events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = q }, hits);
                    if (first == 0 && hits.Count == 0)
                    {
                        return p;
                    }
                }
            }
            return new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
        }

        private static string ActiveTool => PlayerController.Instance.ActiveTool != null ? PlayerController.Instance.ActiveTool.name : "none";

        private static void ResetTool()
        {
            ToolMenu.Instance.ClearSelection();
            SelectTool.Instance.Activate();
        }

        private static IEnumerator TapAndToolWheel(Report r)
        {
            ResetTool();
            // A tap must end within the hold time: the first frames after the tool change are slow in a large colony.
            yield return Kit.Frames(10);
            yield return Tap(global::Action.Dig);
            r.Equal("DigTool", ActiveTool, "tap of Dig: active tool");
            r.Check(DeckInput.Mode == null, "tap of Dig: no wheel");
            ResetTool();
            yield return Kit.Frames(2);

            string savedFavourites = GravitasToolkit.Core.Options.Instance.SteamDeckToolFavourites;
            GravitasToolkit.Core.Options.Instance.SteamDeckToolFavourites = string.Empty;
            yield return Hold(global::Action.Dig);
            var wheel = DeckInput.Mode as ToolWheel;
            if (!r.Require(wheel != null, "hold of Dig: tool wheel open", "mode=" + DeckInput.Mode))
            {
                yield break;
            }
            r.Equal("SelectTool", ActiveTool, "hold of Dig: the game did not see the press");
            r.Equal(7, wheel.View.Items.Count, "tool wheel: six favourites and All");
            r.Equal(-1, wheel.View.Hot, "tool wheel opens with nothing aimed");
            int mop = SlotOf(wheel, i => (string)i.Id == "MopTool");
            yield return SteerTo(wheel, mop);
            yield return Press(global::Action.Dig, false);
            r.Equal("MopTool", ActiveTool, "steer to Mop and release: active tool");
            r.Check(DeckInput.Mode == null, "wheel closed after choosing");
            r.Equal("MopTool", GravitasToolkit.Features.SteamDeck.Hud.DeckOverlays.LastTool?.toolName, "Mop is the centre now");
            ResetTool();
            yield return Hold(global::Action.Dig);
            yield return Press(global::Action.Dig, false);
            r.Equal("MopTool", ActiveTool, "released in the centre: the last tool");

            ToolMenu.Instance.PriorityScreen.SetScreenPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 8));
            yield return Hold(global::Action.Dig);
            yield return Tap(global::Action.ZoomOut);
            r.Equal(7, ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority().priority_value, "L1 on the tool wheel: priority down");
            yield return Tap(global::Action.ZoomIn);
            yield return Tap(global::Action.ZoomIn);
            yield return Tap(global::Action.ZoomIn);
            yield return Tap(global::Action.ZoomIn);
            r.Check(ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority().priority_class == PriorityScreen.PriorityClass.topPriority,
                "R1 past 9: Top Priority");

            // Y in All: the list is full (six); Mop taken out, then B back to the first ring, where Mop is gone once it closes.
            wheel = DeckInput.Mode as ToolWheel;
            yield return SteerTo(wheel, wheel.View.Items.Count - 1);
            yield return Tap(global::Action.MouseLeft);
            r.Equal(ToolMenu.Instance.basicTools.Count, wheel.View.Items.Count, "All: every tool");
            int disinfect = SlotOf(wheel, i => (string)i.Id == "DisinfectTool");
            yield return SteerTo(wheel, disinfect);
            yield return Tap(global::Action.BuildingCancel);
            r.Check(!wheel.View.Items[disinfect].Favourite, "Y with six favourites: refused");
            mop = SlotOf(wheel, i => (string)i.Id == "MopTool");
            yield return SteerTo(wheel, mop);
            yield return Tap(global::Action.BuildingCancel);
            r.Check(!wheel.View.Items[mop].Favourite, "Y on a favourite in All: star removed");
            yield return Tap(global::Action.MouseRight);
            r.Equal(6, wheel.View.Items.Count, "B in All: back to the first ring (five and All)");
            r.Check(DeckInput.Mode == wheel, "B in All: the wheel stays");
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckInput.Mode == null, "B closes the tool wheel");
            yield return Press(global::Action.Dig, false);
            r.Equal("MopTool", ActiveTool, "B then release: tool unchanged");
            r.Check(!GravitasToolkit.Core.Options.Instance.SteamDeckToolFavourites.Contains("MopTool"), "favourites saved without Mop",
                GravitasToolkit.Core.Options.Instance.SteamDeckToolFavourites);
            GravitasToolkit.Core.Options.Instance.SteamDeckToolFavourites = savedFavourites;
            ToolMenu.Instance.PriorityScreen.SetScreenPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 5));
            GravitasToolkit.Features.SteamDeck.Hud.DeckOverlays.SetLastTool(null);
        }
        private static IEnumerator AreaTwoPress(Report r)
        {
            ResetTool();
            yield return Tap(global::Action.Mop);
            DragTool tool = PlayerController.Instance.ActiveTool as DragTool;
            if (!r.Require(tool != null, "Mop tool active", "tool=" + ActiveTool))
            {
                yield break;
            }
            Vector3 start = FreeSpot();
            r.Info("map spot without UI: " + start);
            KInputManager.virtualCursorPos = new Vector3F(start.x, start.y, 0f);
            yield return Tap(global::Action.MouseLeft);
            r.Check(tool.dragging, "first press and release: still dragging");
            r.Check(DeckInput.AreaWaitsForConfirm, "first press: waits for the second");
            KInputManager.virtualCursorPos = new Vector3F(start.x + 60f, start.y - 40f, 0f);
            yield return Press(global::Action.MouseLeft, true);
            r.Check(!tool.dragging, "second press: drag done");
            r.Check(!DeckInput.AreaWaitsForConfirm, "second press: no longer waiting");
            yield return Press(global::Action.MouseLeft, false);

            yield return Tap(global::Action.MouseLeft);
            r.Check(DeckInput.AreaWaitsForConfirm, "cancel: first press waits");
            tool.CancelDragging();
            yield return Kit.Frames(3);
            bool disabled = KScreenManager.inputDisabled;
            KScreenManager.inputDisabled = false;
            pad.Dispatch();
            KScreenManager.inputDisabled = disabled;
            yield return Kit.Frames(2);
            r.Check(!DeckInput.AreaWaitsForConfirm, "cancel: wait dropped");
            ToolMenu.Instance.ClearSelection();
            SelectTool.Instance.Activate();
        }

        private static IEnumerator MenuWheel(Report r)
        {
            ManagementMenu menu = ManagementMenu.Instance;
            yield return Hold(global::Action.ManageSkills);
            var wheel = DeckInput.Mode as ScreensWheel;
            if (!r.Require(wheel != null, "hold of D-pad (Skills): screens wheel", "mode=" + DeckInput.Mode))
            {
                yield break;
            }
            r.Equal(-1, wheel.View.Hot, "screens wheel opens with nothing aimed");
            int skills = SlotOf(wheel, i => i.Name == UiText.Plain(STRINGS.UI.SKILLS));
            r.Check(skills >= 0 && Mathf.Approximately(wheel.View.AngleOf(skills), 0f), "Skills at the top");
            int vitals = SlotOf(wheel, i => i.Name == UiText.Plain(STRINGS.UI.VITALS));
            yield return SteerTo(wheel, vitals);
            yield return Tap(global::Action.MouseLeft);
            yield return Press(global::Action.ManageSkills, false);
            r.Check(menu.activeScreen != null && menu.activeScreen.toggleInfo == menu.vitalsInfo, "A on Vitals: Vitals screen open",
                "active=" + menu.activeScreen?.toggleInfo?.text);
            r.Check(DeckInput.Mode == null, "menu wheel closed after choosing");
            yield return Tap(global::Action.ManageVitals);
            r.Check(menu.activeScreen == null, "Vitals hotkey closes it again", "active=" + menu.activeScreen?.toggleInfo?.text);

            yield return Tap(global::Action.ManagePriorities);
            r.Check(menu.activeScreen != null && menu.activeScreen.toggleInfo == menu.jobsInfo, "tap of D-pad (Priorities): Priorities screen",
                "active=" + menu.activeScreen?.toggleInfo?.text);
            r.Check(DeckInput.Mode == null, "tap of D-pad: no wheel");
            yield return Tap(global::Action.ManagePriorities);
            r.Check(menu.activeScreen == null, "second tap closes it");
        }

        private static IEnumerator OverlayWheel(Report r)
        {
            string savedFavourites = GravitasToolkit.Core.Options.Instance.SteamDeckOverlayFavourites;
            GravitasToolkit.Core.Options.Instance.SteamDeckOverlayFavourites = string.Empty;
            yield return Hold(global::Action.RotateBuilding);
            var wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.OverlayWheel;
            if (!r.Require(wheel != null, "hold of Rotate (R4): overlay wheel", "mode=" + DeckInput.Mode))
            {
                yield break;
            }
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.None.ID, "hold: no overlay shown yet");
            r.Equal(7, wheel.View.Items.Count, "overlay wheel: six favourites and All");
            yield return SteerTo(wheel, 0);
            yield return Tap(global::Action.MouseLeft);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.Power.ID, "A on the first slot: Power overlay",
                "mode=" + OverlayScreen.Instance.GetMode());
            yield return Press(global::Action.RotateBuilding, false);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.Power.ID, "release after A: overlay stays");
            yield return Hold(global::Action.RotateBuilding);
            yield return Press(global::Action.RotateBuilding, false);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.None.ID, "released in the centre with Power on: off",
                "mode=" + OverlayScreen.Instance.GetMode());
            yield return Tap(global::Action.RotateBuilding);
            r.Check(DeckInput.Mode == null && OverlayScreen.Instance.GetMode() == OverlayModes.Power.ID, "tap of Rotate with nothing to rotate: the last overlay back",
                "mode=" + OverlayScreen.Instance.GetMode());
            yield return Tap(global::Action.RotateBuilding);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.None.ID, "tap again: overlay off", "mode=" + OverlayScreen.Instance.GetMode());

            // L1 / R1 on Temperature: the legend's mode, set for when it comes on, then followed live.
            yield return Hold(global::Action.RotateBuilding);
            wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.OverlayWheel;
            int temperature = SlotOf(wheel, i => i.Id is HashedString m && m == OverlayModes.Temperature.ID);
            yield return SteerTo(wheel, temperature);
            Game.TemperatureOverlayModes before = Game.Instance.temperatureOverlayMode;
            yield return Tap(global::Action.ZoomIn);
            r.Check(Game.Instance.temperatureOverlayMode != before, "R1 on Temperature: next mode", before + " -> " + Game.Instance.temperatureOverlayMode);
            yield return Tap(global::Action.MouseLeft);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.Temperature.ID, "A on Temperature: on");
            yield return Press(global::Action.RotateBuilding, false);
            yield return Hold(global::Action.RotateBuilding);
            wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.OverlayWheel;
            yield return SteerTo(wheel, temperature);
            yield return Tap(global::Action.ZoomOut);
            r.Equal(before, Game.Instance.temperatureOverlayMode, "L1 with Temperature on: back, live");
            yield return Tap(global::Action.MouseRight);
            yield return Press(global::Action.RotateBuilding, false);
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            GravitasToolkit.Core.Options.Instance.SteamDeckOverlayFavourites = savedFavourites;
        }
        private static IEnumerator BuildWheel(Report r)
        {
            ResetTool();
            DeckWheels.ForgetRecent();
            yield return Hold(global::Action.BuildingCancel);
            var wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.BuildWheel;
            if (!r.Require(wheel != null, "hold of Y: build wheel", "mode=" + DeckInput.Mode))
            {
                yield break;
            }
            r.Equal(PlanScreen.Instance.toggleEntries.Count, wheel.View.Items.Count, "every build category, locked ones too");
            r.Equal(-1, wheel.View.Hot, "build wheel opens with nothing aimed");
            yield return Press(global::Action.BuildingCancel, false);
            r.Check(DeckInput.Mode == wheel, "released in the centre: the wheel stays");
            yield return SteerTo(wheel, 0);
            yield return Tap(global::Action.MouseLeft);
            r.Check(DeckInput.Mode == wheel && wheel.View.Items.Count <= 8 && wheel.View.Hot == 0, "A on Base: its ring, the first building aimed",
                "items=" + wheel.View.Items.Count + " hot=" + wheel.View.Hot);
            string first = wheel.View.HotItem?.Name;
            yield return Tap(global::Action.MouseRight);
            r.Equal(0, wheel.View.Hot, "B in a category: back to the categories on it");
            yield return Tap(global::Action.MouseLeft);
            yield return Tap(global::Action.MouseLeft);
            r.Check(DeckInput.Mode == null, "A on a building: closed");
            string tool = ActiveTool;
            r.Check(tool == "BuildTool" || tool == "PrebuildTool" || tool == "UtilityBuildTool", "placing a building", "tool=" + tool);
            yield return Hold(global::Action.RotateBuilding);
            r.Check(DeckInput.Mode == null, "hold of Rotate while placing: no wheel (it rotates)", "mode=" + DeckInput.Mode);
            yield return Press(global::Action.RotateBuilding, false);
            r.Equal(1, DeckWheels.Recent.Count, "recent buildings");
            yield return Tap(global::Action.BuildingCancel);
            r.Check(DeckInput.Mode is GravitasToolkit.Features.SteamDeck.BuildWheel, "Y tap while placing: the build wheel", "mode=" + DeckInput.Mode);
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckInput.Mode == null && (ActiveTool == tool), "B: closed, the building still in hand", "tool=" + ActiveTool);
            PlanScreen.Instance.CloseRecipe();
            ResetTool();
            yield return Kit.Frames(2);

            yield return Tap(global::Action.BuildingCancel);
            r.Check(DeckInput.Mode == null && ActiveTool == tool, "Y tap with nothing in hand: the last building at once", "tool=" + ActiveTool);
            PlanScreen.Instance.CloseRecipe();
            ResetTool();
            yield return Kit.Frames(2);
            yield return Tap(global::Action.Dig);
            yield return Tap(global::Action.BuildingCancel);
            wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.BuildWheel;
            r.Check(wheel != null && ActiveTool == "DigTool", "Y tap with a tool in hand: the wheel, the tool stays", "tool=" + ActiveTool);
            yield return Tap(global::Action.MouseLeft);
            r.Check(DeckInput.Mode == null && ActiveTool == tool, "A on the centre: the last building replaces the tool", "tool=" + ActiveTool);
            PlanScreen.Instance.CloseRecipe();
            ResetTool();
            yield return Kit.Frames(2);

            yield return Hold(global::Action.BuildingCancel);
            yield return Press(global::Action.BuildingCancel, false);
            int before = PlanScreen.Instance.GetBuildingPriority().priority_value;
            yield return Tap(global::Action.ZoomIn);
            PrioritySetting after = PlanScreen.Instance.GetBuildingPriority();
            r.Check(after.priority_class == PriorityScreen.PriorityClass.topPriority || after.priority_value == before + 1, "R1: construction priority up",
                before + " -> " + after.priority_value);
            yield return Tap(global::Action.ZoomOut);
            r.Equal(before, PlanScreen.Instance.GetBuildingPriority().priority_value, "L1: back");

            GravitasToolkit.Features.SteamDeck.BuildWheel.KeyboardOverride = "tile";
            wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.BuildWheel;
            yield return Tap(global::Action.BuildingCancel);
            r.Check(wheel != null && wheel.View.Items.Count > 0 && wheel.View.Items[0].Name.IndexOf("Tile", System.StringComparison.OrdinalIgnoreCase) >= 0,
                "Y: search results for \"tile\"", wheel != null && wheel.View.Items.Count > 0 ? wheel.View.Items[0].Name : "none");
            GravitasToolkit.Features.SteamDeck.BuildWheel.KeyboardOverride = null;
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckInput.Mode == wheel && wheel.View.Items.Count == PlanScreen.Instance.toggleEntries.Count, "B in Search: back to the categories");
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckInput.Mode == null, "B closes the build wheel");
            r.Equal("SelectTool", ActiveTool, "closed: nothing in hand");
            yield return Tap(global::Action.ManageResources);
            r.Equal("CancelTool", ActiveTool, "L5: the Cancel tool");
            ResetTool();
            yield return Kit.Frames(2);
        }

        private static IEnumerator OffAndNotDeck(Report r)
        {
            ResetTool();
            SetOpt("SteamDeck=false", null);
            yield return Hold(global::Action.Dig);
            r.Check(DeckInput.Mode == null, "feature off: no wheel");
            r.Equal("DigTool", ActiveTool, "feature off: the game took the press");
            yield return Press(global::Action.Dig, false);
            SetOpt("SteamDeck=true", null);

            ResetTool();
            SteamDeck.ForceDeck(false);
            SetOpt("SteamDeckOnPc=false", null);
            yield return Hold(global::Action.Dig);
            r.Check(DeckInput.Mode == null, "not a Deck: no wheel");
            r.Equal("DigTool", ActiveTool, "not a Deck: the game took the press");
            yield return Press(global::Action.Dig, false);
            SteamDeck.ForceDeck(true);
            ResetTool();
        }

        private static IEnumerator InterfaceSize(Report r)
        {
            KCanvasScaler scaler = GameScreenManager.Instance.ssOverlayCanvas.GetComponentInParent<Canvas>().rootCanvas.GetComponent<KCanvasScaler>();
            float game = KPlayerPrefs.HasKey(KCanvasScaler.UIScalePrefKey) ? KPlayerPrefs.GetFloat(KCanvasScaler.UIScalePrefKey) / 100f : 1f;
            SetOpt("SteamDeckUiSize=Larger", null);
            yield return Kit.Frames(2);
            r.Near(1.4f, scaler.GetUserScale(), 0.001f, "Deck size 140 %");
            SetOpt("SteamDeckUiSize=Game", null);
            yield return Kit.Frames(2);
            r.Near(game, scaler.GetUserScale(), 0.001f, "Game's size back");
            SetOpt("SteamDeckUiSize=Large", null);
            yield return Kit.Frames(2);
            r.Near(1.25f, scaler.GetUserScale(), 0.001f, "Deck size 125 %");
            SetOpt("SteamDeck=false", null);
            yield return Kit.Frames(2);
            r.Near(game, scaler.GetUserScale(), 0.001f, "feature off: game's size back");
            SetOpt("SteamDeck=true", null);
        }

        private static IEnumerator ModalHidesBar(Report r)
        {
            ResetTool();
            DeckInput.Close();
            yield return Kit.Frames(2);
            PauseScreen.Instance.Show(true);
            yield return Kit.Frames(2);
            try
            {
                DeckInput.Filter(pad, global::Action.ManageDiagnostics, true);
                DeckInput.Filter(pad, global::Action.ManageDiagnostics, false);
                r.Check(DeckInput.Mode == null, "pause menu open: R5 opens no colony panel over it", "mode=" + DeckInput.Mode);
            }
            finally
            {
                DeckInput.Close();
                PauseScreen.Instance.Show(false);
                Kit.Pause();
            }
            yield return Kit.Frames(2);
        }

        /// <summary>
        /// No wheel over the pause menu (the hold is the game's press); over a management screen only the D-pad's screen
        /// wheel; a wheel open when a modal screen comes up closes.
        /// </summary>
        private static IEnumerator NoWheelOverScreens(Report r)
        {
            ResetTool();
            DeckInput.Close();
            PauseScreen.Instance.Show(true);
            yield return Kit.Frames(2);
            try
            {
                yield return Hold(global::Action.ManageSkills);
                r.Check(DeckInput.Mode == null, "pause menu: D-pad hold opens no wheel", "mode=" + DeckInput.Mode);
                yield return Press(global::Action.ManageSkills, false);
                yield return Hold(global::Action.Dig);
                r.Check(DeckInput.Mode == null, "pause menu: Dig hold opens no wheel", "mode=" + DeckInput.Mode);
                r.Equal(global::Action.NumActions, DeckInput.Held, "pause menu: the press was not held back");
                yield return Press(global::Action.Dig, false);
            }
            finally
            {
                PauseScreen.Instance.Show(false);
                Kit.Pause();
            }
            yield return Kit.Frames(2);
            ResetTool();

            if (r.Require(GravitasToolkit.Core.OptionsScreen.Show(), "the mod's options window opens"))
            {
                yield return Kit.Frames(5);
                try
                {
                    yield return Hold(global::Action.BuildingCancel);
                    r.Check(DeckInput.Mode == null, "mod's options window: Build hold opens no wheel", "mode=" + DeckInput.Mode);
                    yield return Press(global::Action.BuildingCancel, false);
                }
                finally
                {
                    GravitasToolkit.Core.OptionsScreen.current?.screen?.Deactivate();
                }
                yield return Kit.Frames(3);
                r.Check(!GravitasToolkit.Core.OptionsScreen.IsOpen, "mod's options window closed");
            }
            ResetTool();

            ManagementMenu menu = ManagementMenu.Instance;
            menu.OpenPriorities();
            yield return Kit.Frames(3);
            yield return Hold(global::Action.RotateBuilding);
            r.Check(DeckInput.Mode == null, "Priorities open: Rotate hold opens no overlay wheel", "mode=" + DeckInput.Mode);
            yield return Press(global::Action.RotateBuilding, false);
            yield return Hold(global::Action.ManageSkills);
            var wheel = DeckInput.Mode as ScreensWheel;
            r.Check(wheel != null, "Priorities open: D-pad hold opens the screens' wheel", "mode=" + DeckInput.Mode);
            if (wheel != null)
            {
                int schedule = SlotOf(wheel, i => i.Name == UiText.Plain(STRINGS.UI.SCHEDULE));
                yield return SteerTo(wheel, schedule);
                yield return Tap(global::Action.MouseLeft);
            }
            yield return Press(global::Action.ManageSkills, false);
            r.Check(menu.activeScreen != null && menu.activeScreen.toggleInfo == menu.scheduleInfo, "screens' wheel over Priorities: Schedule shown",
                "active=" + menu.activeScreen?.toggleInfo?.text);
            menu.CloseAll();
            yield return Kit.Frames(2);

            yield return Hold(global::Action.Dig);
            r.Check(DeckInput.Mode is ToolWheel, "tool wheel open before the pause menu", "mode=" + DeckInput.Mode);
            PauseScreen.Instance.Show(true);
            yield return Kit.Frames(2);
            try
            {
                r.Check(DeckInput.Mode == null, "pause menu shown over a wheel: the wheel closes", "mode=" + DeckInput.Mode);
            }
            finally
            {
                PauseScreen.Instance.Show(false);
                Kit.Pause();
            }
            yield return Press(global::Action.Dig, false);
            r.Equal("SelectTool", ActiveTool, "the closed wheel's release chose nothing");
            ResetTool();
        }

        /// <summary>The game's controller sheets draw their first glyph for every index; the bar's copy draws each one.</summary>
        private static IEnumerator GlyphSheet(Report r)
        {
            string tag = DeckGlyphs.Repaired("<sprite=\"SteamDeckSheet\" index=42>");
            r.Equal("<sprite=\"GravitasToolkitSteamDeckSheet\" index=42>", tag, "Deck glyph tag points at the repaired sheet");
            LocText model = Object.FindObjectOfType<LocText>();
            GameObject probe = Object.Instantiate(model.gameObject, GameScreenManager.Instance.ssOverlayCanvas.transform, false);
            probe.SetActive(true);
            LocText text = probe.GetComponent<LocText>();
            text.key = string.Empty;
            text.richText = true;
            yield return null;
            try
            {
                string first = SpriteUv(text, DeckGlyphs.Repaired("<sprite=\"SteamDeckSheet\" index=0>"));
                string l5 = SpriteUv(text, tag);
                string x = SpriteUv(text, DeckGlyphs.Repaired("<sprite=\"SteamDeckSheet\" index=2>"));
                r.Check(first != null && l5 != null && x != null, "repaired sheet draws sprites", first + " | " + l5 + " | " + x);
                r.Check(first != l5 && first != x && l5 != x, "repaired sheet: each index its own glyph", first + " | " + l5 + " | " + x);
            }
            finally
            {
                Object.Destroy(probe);
            }
        }

        private static string SpriteUv(LocText text, string tag)
        {
            text.text = tag;
            text.ForceMeshUpdate();
            TMPro.TMP_TextInfo info = text.textInfo;
            if (info.characterCount < 1 || info.characterInfo[0].elementType != TMPro.TMP_TextElementType.Sprite)
            {
                return null;
            }
            return info.characterInfo[0].vertex_BL.uv + "-" + info.characterInfo[0].vertex_TR.uv;
        }

        private static IEnumerator Shot(string what, Report r)
        {
            switch (what)
            {
                case "tools":
                    yield return Hold(global::Action.Dig);
                    yield return SteerTo((WheelMode)DeckInput.Mode, 2);
                    break;
                case "toolsall":
                    yield return Hold(global::Action.Dig);
                    yield return SteerTo((WheelMode)DeckInput.Mode, 6);
                    yield return Tap(global::Action.MouseLeft);
                    yield return SteerTo((WheelMode)DeckInput.Mode, 4);
                    break;
                case "overlaysall":
                    yield return Hold(global::Action.RotateBuilding);
                    yield return SteerTo((WheelMode)DeckInput.Mode, 6);
                    yield return Tap(global::Action.MouseLeft);
                    break;
                case "temperature":
                    yield return Hold(global::Action.RotateBuilding);
                    yield return SteerTo((WheelMode)DeckInput.Mode, 4);
                    break;
                case "build":
                    yield return Hold(global::Action.BuildingCancel);
                    yield return SteerTo((WheelMode)DeckInput.Mode, 5);
                    break;
                case "grid":
                    yield return Hold(global::Action.BuildingCancel);
                    yield return SteerTo((WheelMode)DeckInput.Mode, 0);
                    yield return Tap(global::Action.MouseLeft);
                    break;
                case "search":
                    GravitasToolkit.Features.SteamDeck.BuildWheel.KeyboardOverride = "pipe";
                    yield return Hold(global::Action.BuildingCancel);
                    yield return Press(global::Action.BuildingCancel, false);
                    yield return Tap(global::Action.BuildingCancel);
                    GravitasToolkit.Features.SteamDeck.BuildWheel.KeyboardOverride = null;
                    break;
                case "menus":
                    yield return Hold(global::Action.ManageSkills);
                    break;
                case "overlays":
                    yield return Hold(global::Action.RotateBuilding);
                    break;
                case "area":
                    ResetTool();
                    yield return Tap(global::Action.Dig);
                    Vector3 start = FreeSpot();
                    KInputManager.virtualCursorPos = new Vector3F(start.x - 200f, start.y + 100f, 0f);
                    yield return Tap(global::Action.MouseLeft);
                    KInputManager.virtualCursorPos = new Vector3F(start.x + 150f, start.y - 120f, 0f);
                    yield return Kit.Frames(4);
                    break;
            }
            r.Check(true, "left open: " + what + " mode=" + DeckInput.Mode);
        }
    }
}
