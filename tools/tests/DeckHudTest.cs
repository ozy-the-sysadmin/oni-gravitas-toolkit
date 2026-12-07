// GravitasToolkit SteamDeck, the compact HUD (build step 1). Buttons go through KInputController.QueueControllerEvent,
// as Steam Input's do, on a test gamepad; the machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: the HUD is shown and the game's notification list, overlay bar and diagnostics are shrunk; R5 tap opens the
// colony panel and closes it; in the panel R1 previews the next asteroid (camera stays), A goes there, B closes; a View
// tap pauses and unpauses; a View hold opens the alerts list (replacing the panel); X closes a panel and starts digging;
// hold B goes back to the world from a tool in hand; three B presses show the hold-B tip once; the All resources search filters.
// arg: "" = all checks; "shot:panel" | "shot:preview" | "shot:alerts" | "shot:nudge" | "shot:resources" = leave that open for a screenshot; "close".
using System.Collections;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using GravitasToolkit.Features.SteamDeck.Hud;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckHudTest
    {
        private static KInputController pad;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DeckHud", output);
            SteamDeck.ForceDeck(true);
            SetOpt("SteamDeckHud=true", null);
            pad = new KInputController(true);
            pad.inputHandler = Global.GetInputManager().GetDefaultController().inputHandler;
            Kit.Pause();
            yield return Kit.Frames(5);
            DeckInput.Open(null);
            if (arg == "close")
            {
                r.Summary();
                yield break;
            }
            if (arg.StartsWith("shot:"))
            {
                yield return Shot(arg.Substring(5));
                r.Summary();
                yield break;
            }
            if (!r.Require(DeckHud.Shown, "the Deck HUD is shown"))
            {
                r.Summary();
                yield break;
            }
            r.Check(NotificationScreen.Instance.transform.localScale == Vector3.zero, "the game's notification list is shrunk");
            r.Check(OverlayMenu.Instance.transform.localScale == Vector3.zero, "the game's overlay bar is shrunk");

            yield return Tap(global::Action.ManageDiagnostics);
            r.Check(DeckColonyPanel.IsOpen, "R5 tap opens the colony panel");
            int start = ClusterManager.Instance.activeWorldId;
            yield return Tap(global::Action.ZoomIn);
            int previewed = PanelWorld();
            r.Check(previewed != start && ClusterManager.Instance.activeWorldId == start, "R1 previews another asteroid, the camera stays",
                "previewed=" + previewed + " active=" + ClusterManager.Instance.activeWorldId);
            yield return Tap(global::Action.ZoomOut);
            r.Check(PanelWorld() == start, "L1 comes back");
            yield return Tap(global::Action.ManageDiagnostics);
            r.Check(!DeckColonyPanel.IsOpen, "R5 tap again closes it");

            yield return Tap(global::Action.ManageDiagnostics);
            yield return Tap(global::Action.MouseRight);
            r.Check(!DeckColonyPanel.IsOpen && DeckInput.Mode == null, "B closes the panel");

            bool paused = SpeedControlScreen.Instance.IsPaused;
            yield return Tap(global::Action.TogglePause);
            r.Check(SpeedControlScreen.Instance.IsPaused != paused, "a View tap toggles the pause");
            yield return Tap(global::Action.TogglePause);
            Kit.Pause();

            yield return Tap(global::Action.ManageDiagnostics);
            yield return HoldAndRelease(global::Action.TogglePause);
            r.Check(DeckAlerts.IsOpen && !DeckColonyPanel.IsOpen, "a View hold opens the alerts list in place of the panel");
            r.Check(SpeedControlScreen.Instance.IsPaused, "the hold does not unpause");
            yield return HoldAndRelease(global::Action.TogglePause);
            r.Check(!DeckAlerts.IsOpen, "a second View hold closes it");

            yield return Tap(global::Action.ManageDiagnostics);
            // A tap must end within the hold time: the first frames after a change are slow in a large colony.
            yield return Kit.Frames(10);
            float tapStart = Time.unscaledTime;
            yield return Tap(global::Action.Dig);
            r.Check(!DeckColonyPanel.IsOpen && PlayerController.Instance.ActiveTool is DigTool, "X closes the panel and takes the dig tool",
                "tool=" + PlayerController.Instance.ActiveTool + " mode=" + DeckInput.Mode + " tap took " + (Time.unscaledTime - tapStart).ToString("0.00") + " s");

            yield return Press(global::Action.MouseRight, true);
            yield return Kit.RealSeconds(0.45f);
            yield return Kit.Frames(2);
            yield return Press(global::Action.MouseRight, false);
            r.Check(PlayerController.Instance.ActiveTool is SelectTool, "hold B goes back to the world", "tool=" + PlayerController.Instance.ActiveTool);

            yield return Tap(global::Action.ManageDiagnostics);
            yield return Tap(global::Action.ZoomIn);
            int target = PanelWorld();
            yield return Tap(global::Action.ManageStarmap);
            yield return Tap(global::Action.ManageStarmap);
            yield return Tap(global::Action.MouseLeft);
            yield return Kit.RealSeconds(2f);
            r.Check(ClusterManager.Instance.activeWorldId == target, "A on a row while previewing goes to that asteroid",
                "active=" + ClusterManager.Instance.activeWorldId + " target=" + target);
            DeckInput.Open(null);
            CameraController.Instance.ActiveWorldStarWipe(start);
            yield return Kit.RealSeconds(2f);

            // One-time tips: three B presses within 1.5 s show "hold B" once, and it is remembered.
            GravitasToolkit.Core.Options.Instance.SteamDeckNudgesSeen = string.Empty;
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(global::Action.MouseRight);
            }
            r.Check(GravitasToolkit.Core.Options.Instance.SteamDeckNudgesSeen.Contains(DeckNudges.HoldB) && DeckHud.Root.Find("Nudge") != null,
                "three B presses show the hold-B tip", "seen=" + GravitasToolkit.Core.Options.Instance.SteamDeckNudgesSeen);
            yield return Kit.RealSeconds(2.2f);
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(global::Action.MouseRight);
            }
            r.Check(DeckHud.Root.Find("Nudge") == null, "the tip shows only once");

            // All resources: the search row filters by name.
            yield return Tap(global::Action.ManageDiagnostics);
            object colony = DeckInput.Mode;
            MethodInfo openPage = colony.GetType().GetMethod("OpenPage", BindingFlags.NonPublic | BindingFlags.Instance);
            System.Type pageType = colony.GetType().GetNestedType("Page", BindingFlags.NonPublic);
            openPage.Invoke(colony, new[] { System.Enum.Parse(pageType, "Resources") });
            int all = PanelRowCount(colony);
            colony.GetType().GetField("search", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(colony, "Water");
            colony.GetType().GetMethod("Refresh", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(colony, new object[] { true });
            int filtered = PanelRowCount(colony);
            r.Check(filtered > 1 && filtered < all, "a search keeps only the matching resources", "all=" + all + " filtered=" + filtered);
            DeckInput.Open(null);
            r.Summary();
        }

        private static int PanelWorld()
        {
            object panel = DeckInput.Mode;
            FieldInfo field = panel?.GetType().GetField("world", BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? (int)field.GetValue(panel) : -1;
        }

        private static int PanelRowCount(object colony)
        {
            DeckListPanel panel = (DeckListPanel)colony.GetType().GetField("panel", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(colony);
            return panel.Rows.Count;
        }

        private static IEnumerator Shot(string what)
        {
            switch (what)
            {
                case "panel":
                    yield return Tap(global::Action.ManageDiagnostics);
                    break;
                case "preview":
                    yield return Tap(global::Action.ManageDiagnostics);
                    yield return Tap(global::Action.ZoomIn);
                    yield return Tap(global::Action.ZoomIn);
                    break;
                case "nudge":
                    GravitasToolkit.Core.Options.Instance.SteamDeckNudgesSeen = string.Empty;
                    for (int i = 0; i < 3; i++)
                    {
                        yield return Tap(global::Action.MouseRight);
                    }
                    yield return Kit.RealSeconds(0.4f);
                    yield break;
                case "resources":
                    yield return Tap(global::Action.ManageDiagnostics);
                    object colony = DeckInput.Mode;
                    System.Type pageType = colony.GetType().GetNestedType("Page", BindingFlags.NonPublic);
                    colony.GetType().GetMethod("OpenPage", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(colony, new[] { System.Enum.Parse(pageType, "Resources") });
                    break;
                case "alerts":
                    yield return HoldAndRelease(global::Action.TogglePause);
                    break;
            }
            yield return Kit.RealSeconds(1.2f);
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

        private static IEnumerator HoldAndRelease(global::Action action)
        {
            yield return Press(action, true);
            yield return Kit.RealSeconds(0.45f);
            KInputManager.currentControllerIsGamepad = true;
            yield return Kit.Frames(2);
            yield return Press(action, false);
        }
    }
}
