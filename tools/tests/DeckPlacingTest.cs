// GravitasToolkit SteamDeck, step 2: cursor and lines. Buttons go through KInputController.QueueControllerEvent on a test
// gamepad, as in SteamDeckTest; the machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: with a building in hand the D-pad steps the cursor one cell; the bracket and the chip show; A, two steps, A draws a
// line of three (the readout says 3) and the second A ends it; a step across a started line of tiles is ignored; L1 / R1
// tapped step the material (when two are stocked) and leave the building turned as it was; R4 tapped rotates a building
// that turns and brings the last overlay back with one that does not; with Deconstruct R1 steps the filter and the chip
// names it; with the Priority tool R1 raises the priority; a hold of R1 still zooms; with nothing in hand the D-pad opens
// its screen as before.
// arg: "" = all checks; "shot:line" = leave a line of tiles drawn for a screenshot; "shot:tool" = Deconstruct in hand;
// "close".
using System.Collections;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using GravitasToolkit.Features.SteamDeck.Hud;
using HarmonyLib;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckPlacingTest
    {
        private static KInputController pad;
        private static Harmony harmony;

        /// <summary>Under the harness no Steam controller is connected, so the game leaves gamepad mode every frame; on a Deck it stays.</summary>
        private static void KeepGamepad()
        {
            KInputManager.currentControllerIsGamepad = true;
        }

        /// <summary>The game's switch to its virtual input module needs a connected controller: kept idle (standalone module).</summary>
        private static bool SkipSwitch() => false;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            harmony = new Harmony("OniTests.DeckPlacing");
            harmony.Patch(AccessTools.Method(typeof(InputModuleSwitch), "Update"), prefix: new HarmonyMethod(typeof(DeckPlacingTest), nameof(SkipSwitch)));
            harmony.Patch(AccessTools.Method(typeof(GameInputManager), "Update"), postfix: new HarmonyMethod(typeof(DeckPlacingTest), nameof(KeepGamepad)));
            try
            {
                IEnumerator inner = RunInner(arg, output);
                while (inner.MoveNext())
                {
                    yield return inner.Current;
                }
            }
            finally
            {
                // A shot keeps gamepad mode until "close", so the pieces stay at the virtual cursor.
                if (!arg.StartsWith("shot:"))
                {
                    harmony.UnpatchAll("OniTests.DeckPlacing");
                    KInputManager.currentControllerIsGamepad = false;
                }
            }
        }

        private static IEnumerator RunInner(string arg, StringBuilder output)
        {
            Report r = new Report("DeckPlacing", output);
            SteamDeck.ForceDeck(true);
            SetOpt("SteamDeckHud=true", null);
            pad = new KInputController(true);
            pad.inputHandler = Global.GetInputManager().GetDefaultController().inputHandler;
            yield return Kit.Frames(5);
            DeckInput.Open(null);
            ResetTool();
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            yield return Kit.Frames(3);
            if (arg == "close")
            {
                r.Summary();
                yield break;
            }

            Vector3 spot = FreeSpot();
            KInputManager.currentControllerIsGamepad = true;
            DeckCursor.MoveTo(spot);
            KInputManager.virtualCursorPos = new Vector3F(spot.x, spot.y, 0f);

            if (arg == "shot:tool")
            {
                yield return Kit.Frames(2);
                ToolMenu.Instance.ChooseTool(DeckOverlays.ToolByName("DeconstructTool"));
                yield return Kit.Frames(5);
                yield return Tap(global::Action.ZoomIn);
                yield return Kit.RealSeconds(0.3f);
                r.Summary();
                yield break;
            }

            BuildingDef tile = Assets.GetBuildingDef("Tile");
            PlanScreen.Instance.CopyBuildingOrder(tile, null);
            yield return Kit.Frames(5);
            if (!r.Require(DeckHud.BuildingInHand, "Tile in hand", "tool=" + ActiveTool))
            {
                r.Summary();
                yield break;
            }
            // The gamepad's virtual cursor, as on the Deck: its module comes on a frame later and starts at the mouse.
            spot = FreeSpot();
            KInputManager.currentControllerIsGamepad = true;
            yield return Kit.Frames(3);
            KInputManager.currentControllerIsGamepad = true;
            DeckCursor.MoveTo(spot);
            KInputManager.virtualCursorPos = new Vector3F(spot.x, spot.y, 0f);
            yield return Kit.Frames(2);
            int cell = DeckPlacing.CursorCell();
            yield return Tap(global::Action.ManageResearch);
            int stepped = DeckPlacing.CursorCell();
            r.Equal(Grid.OffsetCell(cell, 1, 0), stepped, "D-pad right: one cell right");
            r.Check(DeckInput.Mode == null && (ManagementMenu.Instance.activeScreen == null), "D-pad with a building: no wheel, no screen");
            yield return Tap(global::Action.ManagePriorities);
            r.Equal(cell, DeckPlacing.CursorCell(), "D-pad left: back");
            yield return Kit.Frames(2);
            r.Check(DeckPlacing.layer != null && DeckPlacing.layer.gameObject.activeSelf && DeckPlacing.bracket.gameObject.activeSelf, "placing: the bracket shows");
            r.Check(DeckPlacing.chip.gameObject.activeSelf, "placing: the chip shows", "text=" + DeckPlacing.chipText?.text);
            r.Info("chip: " + DeckPlacing.chipText?.text);

            // A line of three.
            BuildTool build = BuildTool.Instance;
            yield return Press(global::Action.MouseLeft, true);
            yield return Press(global::Action.MouseLeft, false);
            r.Check(build.Dragging && DeckInput.AreaWaitsForConfirm, "first A: the line waits");
            yield return Tap(global::Action.ManageResearch);
            yield return Tap(global::Action.ManageResearch);
            int end = DeckPlacing.CursorCell();
            yield return Tap(global::Action.ManageSkills);
            r.Equal(end, DeckPlacing.CursorCell(), "a step across a line of tiles is ignored");
            yield return Kit.Frames(2);
            r.Check(DeckPlacing.readout.gameObject.activeSelf, "line: the readout shows");
            r.Equal("3", DeckPlacing.readoutText.text, "line readout counts three cells");
            if (arg == "shot:line")
            {
                r.Summary();
                yield break;
            }
            yield return Press(global::Action.MouseLeft, true);
            r.Check(!build.Dragging && !DeckInput.AreaWaitsForConfirm, "second A: the line ends");
            yield return Press(global::Action.MouseLeft, false);
            r.Check(DeckHud.BuildingInHand, "the building stays in hand");
            yield return Kit.Frames(2);
            r.Check(!DeckPlacing.readout.gameObject.activeSelf, "line ended: no readout");
            CancelPlans(cell, 3);

            // Hold A and drag: the release ends the line.
            yield return Press(global::Action.MouseLeft, true);
            yield return Tap(global::Action.ManageResearch);
            yield return Press(global::Action.MouseLeft, false);
            r.Check(!build.Dragging && !DeckInput.AreaWaitsForConfirm, "hold A and drag: the release ends the line");
            CancelPlans(cell, 2);
            yield return Tap(global::Action.ManagePriorities);

            // Materials.
            MaterialSelector selector = PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.materialSelectors[0];
            int stocked = 0;
            foreach (var pair in selector.ElementToggles)
            {
                if (pair.Value.gameObject.activeSelf && selector.IsEnoughMass(pair.Key))
                {
                    stocked++;
                }
            }
            r.Info("tile materials stocked: " + stocked);
            Tag before = selector.CurrentSelectedElement;
            yield return Tap(global::Action.ZoomIn);
            if (stocked >= 2)
            {
                r.Check(selector.CurrentSelectedElement != before, "R1 while placing: next material", before + " -> " + selector.CurrentSelectedElement);
                yield return Tap(global::Action.ZoomOut);
                r.Equal(before, selector.CurrentSelectedElement, "L1: back to the first");
            }
            r.Check(DeckHud.BuildingInHand, "material step: building still in hand");

            // R4: a tile does not turn, the last overlay comes back.
            yield return Tap(global::Action.RotateBuilding);
            HashedString overlay = OverlayScreen.Instance.GetMode();
            r.Check(overlay != OverlayModes.None.ID, "R4 with a tile: the last overlay", "mode=" + overlay);
            r.Check(DeckHud.BuildingInHand, "R4 with a tile: building still in hand");
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            yield return Kit.Frames(2);

            BuildingDef bridge = Assets.GetBuildingDef("LiquidConduitBridge");
            PlanScreen.Instance.CopyBuildingOrder(bridge, null);
            yield return Kit.Frames(5);
            if (BuildTool.Instance.CanRotate())
            {
                Orientation turned = BuildTool.Instance.GetBuildingOrientation;
                yield return Tap(global::Action.RotateBuilding);
                r.Check(BuildTool.Instance.GetBuildingOrientation != turned, "R4 with a bridge: it turns", turned + " -> " + BuildTool.Instance.GetBuildingOrientation);
                r.Check(DeckInput.Mode == null, "R4 with a bridge: no wheel");
                Orientation now = BuildTool.Instance.GetBuildingOrientation;
                yield return Tap(global::Action.ZoomIn);
                yield return Kit.Frames(2);
                r.Equal(now, BuildTool.Instance.GetBuildingOrientation, "a material step keeps the turn");
            }
            else
            {
                r.Info("bridge does not rotate here");
            }
            ResetTool();
            yield return Kit.Frames(3);

            // Deconstruct: R1 steps the filter.
            ToolMenu.Instance.ChooseTool(DeckOverlays.ToolByName("DeconstructTool"));
            yield return Kit.Frames(5);
            FilteredDragTool deconstruct = PlayerController.Instance.ActiveTool as FilteredDragTool;
            if (r.Require(deconstruct != null, "Deconstruct in hand", "tool=" + ActiveTool))
            {
                string first = OnFilter(deconstruct);
                yield return Tap(global::Action.ZoomIn);
                string second = OnFilter(deconstruct);
                r.Check(first != second, "R1 with Deconstruct: next filter", first + " -> " + second);
                yield return Kit.Frames(2);
                r.Check(DeckPlacing.chipText.text.Contains("·"), "tool chip: name · filter", "text=" + DeckPlacing.chipText.text);
                yield return Tap(global::Action.ZoomOut);
                r.Equal(first, OnFilter(deconstruct), "L1: back");
                yield return Tap(global::Action.ZoomOut);
                r.Check(OnFilter(deconstruct) != first, "L1 at the first filter wraps to the last", OnFilter(deconstruct));
                yield return Tap(global::Action.ZoomIn);
            }
            ResetTool();
            yield return Kit.Frames(3);

            // Priority tool: R1 raises the priority; a hold zooms.
            ToolMenu.Instance.ChooseTool(DeckOverlays.ToolByName("PrioritizeTool"));
            yield return Kit.Frames(5);
            PriorityScreen priority = ToolMenu.Instance.PriorityScreen;
            PrioritySetting saved = priority.GetLastSelectedPriority();
            priority.SetScreenPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 5));
            yield return Tap(global::Action.ZoomIn);
            r.Equal(6, priority.GetLastSelectedPriority().priority_value, "R1 with the Priority tool: priority 6");
            float zoom = CameraController.Instance.targetOrthographicSize;
            yield return Press(global::Action.ZoomIn, true);
            yield return Kit.RealSeconds(0.6f);
            KInputManager.currentControllerIsGamepad = true;
            yield return Press(global::Action.ZoomIn, false);
            // The camera zooms only with the real mouse over its window, which the background harness's is not.
            r.Check(DeckInput.bumperZooms, "hold of R1: its press goes to the game (zoom)");
            r.Info("zoom " + zoom + " -> " + CameraController.Instance.targetOrthographicSize);
            r.Equal(6, priority.GetLastSelectedPriority().priority_value, "hold of R1: priority unchanged");
            priority.SetScreenPriority(saved);
            ResetTool();
            yield return Kit.Frames(3);

            // Nothing in hand: the D-pad opens its screen as before.
            yield return Tap(global::Action.ManagePriorities);
            r.Check(ManagementMenu.Instance.activeScreen != null, "D-pad with nothing in hand: its screen");
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(2);
            r.Check(DeckPlacing.layer == null || !DeckPlacing.layer.gameObject.activeSelf, "nothing in hand: no placing pieces");
            r.Summary();
        }

        private static string OnFilter(FilteredDragTool tool)
        {
            foreach (ToolParameterMenu.ToggleData filter in tool.currentFilters)
            {
                if (filter.IsOn)
                {
                    return filter.name;
                }
            }
            return null;
        }

        /// <summary>Cancels the tile plans the test made from <paramref name="cell"/> rightwards.</summary>
        private static void CancelPlans(int cell, int count)
        {
            for (int i = 0; i < count; i++)
            {
                GameObject plan = Grid.Objects[Grid.OffsetCell(cell, i, 0), (int)ObjectLayer.FoundationTile];
                if (plan != null && plan.GetComponent<Constructable>() != null)
                {
                    plan.Trigger((int)GameHashes.Cancel);
                }
            }
        }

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

        private static Vector3 FreeSpot()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            for (float fy = 0.35f; fy <= 0.65f; fy += 0.05f)
            {
                for (float fx = 0.3f; fx <= 0.6f; fx += 0.05f)
                {
                    Vector3 p = new Vector3(Screen.width * fx, Screen.height * fy, 0f);
                    hits.Clear();
                    events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = p }, hits);
                    if (hits.Count == 0)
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
    }
}
