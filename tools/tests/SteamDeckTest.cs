// GravitasToolkit SteamDeck. There is no Steam Input under Moono, so the test makes its own gamepad controller, hands its
// events to the game's input handlers, and presses buttons through KInputController.QueueControllerEvent, the method
// every Steam Input button goes through. The machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: a tap of Dig still digs; holding Dig opens the tool wheel, the stick picks, the release chooses; the bumpers
// set the priority and B closes; area tools take two presses (and a cancel releases the first); holding Rotate (R5)
// shows the overlay wheel (not while placing, where it rotates); a D-pad hold opens the management screens and a tap
// still opens its own; the build wheel opens a category grid that places a building, which the recent wheel then lists; off, or
// not on a Deck, a hold is the game's own press; the Deck interface size replaces the game's and gives it back; the bar
// hides while a modal screen (the pause menu) is open, and no wheel opens there (a D-pad hold over Priorities still opens the
// screens' wheel, Rotate there does not; a wheel open when the pause menu comes up closes); its controller glyphs come from a repaired sheet that draws each
// glyph (the game's draws the first one for every index).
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

        /// <summary>The bar's text now. The harness's own input keeps telling the game the mouse is in use, which hides
        /// the bar; the test's controller is put back in use first.</summary>
        private static string Bar()
        {
            KInputManager.currentControllerIsGamepad = true;
            DeckHints.Tick();
            return DeckHints.Shown;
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

            yield return Hold(global::Action.Dig);
            r.Check(DeckInput.Mode is ToolWheel, "hold of Dig: tool wheel open", "mode=" + DeckInput.Mode);
            r.Equal("SelectTool", ActiveTool, "hold of Dig: the game did not see the press");
            string bar = Bar();
            r.Check(bar.Contains(DeckText.USE), "hint bar names Use", "bar='" + bar + "'");
            var tools = ToolMenu.Instance.basicTools;
            int mop = tools.FindIndex(c => c.tools[0].toolName == "MopTool");
            yield return Steer(mop, tools.Count);
            yield return Press(global::Action.Dig, false);
            r.Equal("MopTool", ActiveTool, "steer to Mop and release: active tool");
            r.Check(DeckInput.Mode == null, "wheel closed after choosing");

            int before = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority().priority_value;
            yield return Hold(global::Action.Dig);
            yield return Tap(global::Action.ZoomOut);
            int after = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority().priority_value;
            r.Equal(Mathf.Clamp((before < 1 ? 5 : before) - 1, 1, 9), after, "zoom out on the tool wheel: priority");
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckInput.Mode == null, "B closes the tool wheel");
            yield return Press(global::Action.Dig, false);
            r.Equal("MopTool", ActiveTool, "B then release: tool unchanged");
            ToolMenu.Instance.PriorityScreen.SetScreenPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 5));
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
            string bar = Bar();
            r.Check(bar.Contains(DeckText.CONFIRM), "hint bar names Confirm", "bar='" + bar + "'");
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
            var wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.MenuWheel;
            if (!r.Require(wheel != null, "hold of D-pad (Skills): menu wheel", "mode=" + DeckInput.Mode))
            {
                yield break;
            }
            r.Equal(STRINGS.UI.SKILLS.ToString(), wheel.View.HotItem?.Name, "menu wheel opens on the held direction");
            int vitals = wheel.View.items.FindIndex(i => i.Name == STRINGS.UI.VITALS.ToString());
            yield return Steer(vitals, wheel.View.items.Count);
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
            yield return Hold(global::Action.RotateBuilding);
            r.Check(DeckInput.Mode is GravitasToolkit.Features.SteamDeck.OverlayWheel, "hold of Rotate (R5): overlay wheel", "mode=" + DeckInput.Mode);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.None.ID, "hold: no overlay shown yet");
            int count = OverlayMenu.Instance.overlayToggleInfos.Count(i => (i as OverlayMenu.OverlayToggleInfo)?.IsUnlocked() ?? true);
            yield return Steer(1, count);
            yield return Tap(global::Action.MouseLeft);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.Power.ID, "A on the second slice: Power overlay",
                "mode=" + OverlayScreen.Instance.GetMode());
            yield return Press(global::Action.RotateBuilding, false);
            r.Check(OverlayScreen.Instance.GetMode() == OverlayModes.Power.ID, "release after A: overlay stays");
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            yield return Tap(global::Action.RotateBuilding);
            r.Check(DeckInput.Mode == null && OverlayScreen.Instance.GetMode() == OverlayModes.None.ID, "tap of Rotate with nothing to rotate: nothing");
        }

        private static IEnumerator BuildWheel(Report r)
        {
            ResetTool();
            DeckWheels.ForgetRecent();
            yield return Hold(global::Action.CopyBuilding);
            r.Check(DeckInput.Mode is GravitasToolkit.Features.SteamDeck.BuildWheel, "hold of Copy Building: build wheel", "mode=" + DeckInput.Mode);
            yield return Tap(global::Action.MouseLeft);
            r.Check(DeckInput.Mode is BuildGrid, "A on Base: category grid", "mode=" + DeckInput.Mode);
            yield return Tap(global::Action.MouseLeft);
            r.Check(DeckInput.Mode == null, "A in the grid: closed");
            yield return Press(global::Action.CopyBuilding, false);
            string tool = ActiveTool;
            r.Check(tool == "BuildTool" || tool == "PrebuildTool", "placing a building", "tool=" + tool);
            yield return Hold(global::Action.RotateBuilding);
            r.Check(DeckInput.Mode == null, "hold of Rotate while placing: no wheel (it rotates)", "mode=" + DeckInput.Mode);
            yield return Press(global::Action.RotateBuilding, false);
            r.Equal(1, DeckWheels.Recent.Count, "recent buildings");
            string first = DeckWheels.Recent.Count > 0 ? STRINGS.UI.StripLinkFormatting(DeckWheels.Recent[0].Name) : "";
            PlanScreen.Instance.CloseRecipe();
            ResetTool();
            yield return Kit.Frames(2);

            yield return Hold(global::Action.CopyBuilding);
            yield return Tap(global::Action.ZoomIn);
            var wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.BuildWheel;
            r.Equal(first, wheel?.View.HotItem?.Name, "R1: recent wheel lists the building");
            yield return Tap(global::Action.MouseRight);
            yield return Press(global::Action.CopyBuilding, false);
            r.Check(DeckInput.Mode == null, "B closes the build wheel");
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
            string idle = Bar();
            r.Check(idle.Contains(DeckText.HOLD_TOOLS), "idle bar shown in play", "bar='" + idle + "'");
            PauseScreen.Instance.Show(true);
            yield return Kit.Frames(2);
            try
            {
                r.Equal(string.Empty, Bar(), "pause menu open: no bar over it");
            }
            finally
            {
                PauseScreen.Instance.Show(false);
                Kit.Pause();
            }
            yield return Kit.Frames(2);
            string back = Bar();
            r.Check(back.Contains(DeckText.HOLD_TOOLS), "pause menu closed: bar back", "bar='" + back + "'");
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
                    yield return Hold(global::Action.CopyBuilding);
                    r.Check(DeckInput.Mode == null, "mod's options window: Copy Building hold opens no wheel", "mode=" + DeckInput.Mode);
                    yield return Press(global::Action.CopyBuilding, false);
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
            var wheel = DeckInput.Mode as GravitasToolkit.Features.SteamDeck.MenuWheel;
            r.Check(wheel != null, "Priorities open: D-pad hold opens the screens' wheel", "mode=" + DeckInput.Mode);
            if (wheel != null)
            {
                int schedule = wheel.View.items.FindIndex(i => i.Name == STRINGS.UI.SCHEDULE.ToString());
                yield return Steer(schedule, wheel.View.items.Count);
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
            string tag = DeckHints.Repaired("<sprite=\"SteamDeckSheet\" index=42>");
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
                string first = SpriteUv(text, DeckHints.Repaired("<sprite=\"SteamDeckSheet\" index=0>"));
                string l5 = SpriteUv(text, tag);
                string x = SpriteUv(text, DeckHints.Repaired("<sprite=\"SteamDeckSheet\" index=2>"));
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
                    yield return Steer(6, ToolMenu.Instance.basicTools.Count);
                    break;
                case "build":
                    yield return Hold(global::Action.CopyBuilding);
                    yield return Steer(2, 14);
                    break;
                case "grid":
                    yield return Hold(global::Action.CopyBuilding);
                    yield return Tap(global::Action.MouseLeft);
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
