// GravitasToolkit SteamDeck, the controls page (build step 1). Buttons go through KInputController.QueueControllerEvent,
// as Steam Input's do, on a test gamepad; the machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: Menu opens the pause menu with a "Deck controls" row between Options and Colony Summary; the row opens the page
// on the tab for what the player was doing (In the world, Area tool with the dig tool in hand) and hides the pause menu;
// R1 / L1 change tab (wrapping); D-pad down opens the Placing tab's table block, B closes it, B again closes the page and
// brings the pause menu back; every tab has a row per input.
// arg: "" = all checks; "shot:menu" = the pause menu; "shot:<Tab>" (World, Placing, Table, Panels, Jump, Wheel, ...) = leave the page open on that tab; "close".
using System.Collections;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using GravitasToolkit.Features.SteamDeck.Hud;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckControlsTest
    {
        private static KInputController pad;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DeckControls", output);
            SteamDeck.ForceDeck(true);
            SetOpt("SteamDeckHud=true", null);
            pad = new KInputController(true);
            pad.inputHandler = Global.GetInputManager().GetDefaultController().inputHandler;
            yield return Kit.Frames(5);
            DeckControls.Close();
            if (PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy)
            {
                PauseScreen.Instance.Show(false);
                yield return Kit.Frames(3);
            }
            DeckInput.Open(null);
            SelectTool.Instance.Activate();
            if (arg == "close")
            {
                r.Summary();
                yield break;
            }
            if (arg == "shot:menu")
            {
                yield return Tap(global::Action.Escape);
                yield return Kit.RealSeconds(0.5f);
                r.Summary();
                yield break;
            }
            if (arg.StartsWith("shot:"))
            {
                DeckControls.Open((DeckControlsTable.Tab)System.Enum.Parse(typeof(DeckControlsTable.Tab), arg.Substring(5)));
                yield return Kit.RealSeconds(0.5f);
                r.Summary();
                yield break;
            }

            foreach (DeckControlsTable.Tab t in System.Enum.GetValues(typeof(DeckControlsTable.Tab)))
            {
                int missing = 0;
                foreach (DeckControlsTable.Key k in System.Enum.GetValues(typeof(DeckControlsTable.Key)))
                {
                    if (DeckControlsTable.Get(t, k).Name == null)
                    {
                        missing++;
                    }
                }
                r.Check(missing == 0, "tab " + t + " names every input", "missing=" + missing);
            }

            yield return Tap(global::Action.Escape);
            yield return Kit.Frames(5);
            PauseScreen pause = PauseScreen.Instance;
            if (!r.Require(pause != null && pause.gameObject.activeInHierarchy, "Menu opens the pause menu"))
            {
                r.Summary();
                yield break;
            }
            int row = RowIndex(pause, DeckText.CONTROLS_ROW);
            int options = RowIndex(pause, STRINGS.UI.FRONTEND.PAUSE_SCREEN.OPTIONS);
            int summary = RowIndex(pause, STRINGS.UI.FRONTEND.PAUSE_SCREEN.COLONY_SUMMARY);
            r.Check(row > options && row < summary && options >= 0, "the Deck controls row sits between Options and Colony Summary",
                "options=" + options + " row=" + row + " summary=" + summary);
            if (row < 0)
            {
                r.Summary();
                yield break;
            }
            pause.buttonObjects[row].GetComponent<KButton>().SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(3);
            r.Check(DeckControls.IsOpen && DeckControls.Shown == DeckControlsTable.Tab.World, "the row opens the page on In the world",
                "open=" + DeckControls.IsOpen + " tab=" + DeckControls.Shown);
            r.Check(pause.panelRoot.transform.localScale == Vector3.zero, "the pause menu hides under the page");
            yield return Tap(global::Action.ZoomIn);
            r.Check(DeckControls.Shown == DeckControlsTable.Tab.Placing, "R1: the next tab", "tab=" + DeckControls.Shown);
            yield return Tap(global::Action.ManageStarmap);
            r.Check(DeckControls.Shown == DeckControlsTable.Tab.Table, "D-pad down opens the table block", "tab=" + DeckControls.Shown);
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckControls.IsOpen && DeckControls.Shown == DeckControlsTable.Tab.Placing, "B closes the block, the page stays",
                "tab=" + DeckControls.Shown);
            yield return Tap(global::Action.ZoomOut);
            yield return Tap(global::Action.ZoomOut);
            r.Check(DeckControls.Shown == DeckControlsTable.Tab.Screen, "L1 wraps to the last tab", "tab=" + DeckControls.Shown);
            yield return Tap(global::Action.MouseRight);
            yield return Kit.Frames(2);
            r.Check(!DeckControls.IsOpen && pause.gameObject.activeInHierarchy && pause.panelRoot.transform.localScale == Vector3.one,
                "B closes the page, back to the pause menu");
            pause.Show(false);
            yield return Kit.Frames(3);

            PlayerController.Instance.ActivateTool(DigTool.Instance);
            yield return Kit.Frames(2);
            // The first Menu drops the tool, the second opens the pause menu.
            yield return Tap(global::Action.Escape);
            yield return Kit.Frames(3);
            if (PauseScreen.Instance == null || !PauseScreen.Instance.gameObject.activeInHierarchy)
            {
                yield return Tap(global::Action.Escape);
            }
            yield return Kit.Frames(5);
            pause = PauseScreen.Instance;
            row = RowIndex(pause, DeckText.CONTROLS_ROW);
            if (row >= 0)
            {
                pause.buttonObjects[row].GetComponent<KButton>().SignalClick(KKeyCode.Mouse0);
                yield return Kit.Frames(3);
            }
            r.Check(DeckControls.IsOpen && DeckControls.Shown == DeckControlsTable.Tab.Area, "with the dig tool in hand it opens on Area tool",
                "tab=" + DeckControls.Shown);
            yield return Tap(global::Action.Escape);
            yield return Kit.Frames(2);
            r.Check(!DeckControls.IsOpen, "Menu closes the page");
            if (PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy)
            {
                PauseScreen.Instance.Show(false);
            }
            SelectTool.Instance.Activate();
            yield return Kit.Frames(3);
            r.Summary();
        }

        private static int RowIndex(PauseScreen pause, string text)
        {
            if (pause.buttons == null)
            {
                return -1;
            }
            for (int i = 0; i < pause.buttons.Count; i++)
            {
                if (pause.buttons[i] != null && pause.buttons[i].text == text)
                {
                    return i;
                }
            }
            return -1;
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
    }
}
