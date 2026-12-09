// GravitasToolkit SteamDeck, the compact HUD (build step 1). Buttons go through KInputController.QueueControllerEvent,
// as Steam Input's do, on a test gamepad; the machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: the HUD is shown and the game's notification list, overlay bar and diagnostics are shrunk; R5 tap opens the
// colony panel and closes it; in the panel R1 previews the next asteroid (camera stays), A goes there, B closes; a View
// tap pauses and unpauses; a View hold steps the speed 1 → 2 → 3 → 1 (unpausing, the panel stays, the release does not
// pause); the alerts list leaves the cursor free: A over a row acts on it, A elsewhere closes the list and reaches
// the game; the column stays up, slim beside the details panel while something is selected, and a touch on an asteroid
// goes there; X closes a panel and starts digging; hold B goes back to the world from a tool in hand; three B presses show
// the hold-B tip once; the All resources search filters.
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
            SpeedControlScreen speeds = SpeedControlScreen.Instance;
            speeds.SetSpeed(0);
            StringBuilder seen = new StringBuilder();
            int last = speeds.GetSpeed();
            yield return Press(global::Action.TogglePause, true);
            float holdStart = Time.unscaledTime;
            while (Time.unscaledTime - holdStart < 1.95f)
            {
                pad.Dispatch();
                if (speeds.GetSpeed() != last)
                {
                    last = speeds.GetSpeed();
                    seen.Append(last + 1);
                }
                yield return null;
            }
            bool runningWhileHeld = !speeds.IsPaused;
            yield return Press(global::Action.TogglePause, false);
            pad.Dispatch();
            yield return Kit.Frames(3);
            r.Check(seen.ToString().StartsWith("231", System.StringComparison.Ordinal), "a View hold steps the speed 1 → 2 → 3 → 1", "speeds seen after 1: " + seen);
            r.Check(runningWhileHeld && !speeds.IsPaused, "the steps unpause and the release does not pause again");
            r.Check(DeckColonyPanel.IsOpen, "the colony panel stays open through the hold");
            DeckInput.Open(null);
            Kit.Pause();
            speeds.SetSpeed(0);

            // The alerts list ("+n more" under the column's alerts calls Toggle) leaves the cursor free; Red Alert has a row only while on.
            AlertStateManager.Instance alerts = ClusterManager.Instance.activeWorld.AlertManager;
            alerts.ToggleRedAlert(true);
            DeckAlerts.Toggle();
            yield return Kit.Frames(3);
            r.Check(DeckAlerts.IsOpen && !DeckInput.HoldsCursor, "the alerts list opens with the cursor free");
            DeckListPanel list = AlertsPanel();
            RectTransform redAlertRow = list != null ? RowRect(list, 0) : null;
            if (r.Require(redAlertRow != null, "the alerts list shows its Red Alert row"))
            {
                DeckCursor.MoveTo(DeckCursor.ScreenCentre(redAlertRow));
                yield return Kit.Frames(2);
                yield return Tap(global::Action.MouseLeft);
                yield return Kit.Frames(2);
                r.Check(!alerts.IsRedAlertToggledOn() && (list.Rows.Count == 0 || list.Rows[0].Name != (string)DeckText.RED_ALERT),
                    "A with the cursor on the Red Alert row turns it off and the row goes");
                RectTransform root = list.Root;
                Vector2 outside = DeckCursor.ScreenCentre(root) - new Vector2(root.rect.width * root.lossyScale.x, 0f);
                DeckCursor.MoveTo(outside);
                yield return Kit.Frames(2);
                yield return Tap(global::Action.MouseLeft);
                r.Check(!DeckAlerts.IsOpen && DeckInput.Mode == null, "A with the cursor moved off the list closes it (the click goes to the game)");
            }
            DeckInput.Open(null);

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

            // The column stays up: slim beside the details panel while something is selected; a touch on an asteroid goes there.
            RectTransform column = (RectTransform)DeckHud.Root.Find("Column");
            r.Check(column != null && column.GetComponent<CanvasGroup>().alpha > 0f,
                "the column is up in the world");
            r.Check(DeckHud.Root.Find("Alerts") == null, "the bar has no alerts plate any more");
            BuildingComplete picked = null;
            foreach (BuildingComplete b in Components.BuildingCompletes.Items)
            {
                if (b != null && b.GetMyWorldId() == start && b.GetComponent<KSelectable>() != null)
                {
                    picked = b;
                    break;
                }
            }
            if (r.Require(picked != null, "a building to select"))
            {
                SelectTool.Instance.Select(picked.GetComponent<KSelectable>(), true);
                yield return Kit.Frames(5);
                Transform slim = column.Find("SlimPins");
                Transform worldsPlate = column.Find("Asteroids");
                Vector3[] c = new Vector3[4];
                ((RectTransform)DetailsScreen.Instance.transform).GetWorldCorners(c);
                float detailsRight = c[2].x;
                ((RectTransform)worldsPlate).GetWorldCorners(c);
                r.Check(column.GetComponent<CanvasGroup>().alpha > 0f && slim != null && slim.gameObject.activeSelf,
                    "something selected: the column stays, slim");
                r.Check(detailsRight <= c[0].x + 0.5f, "the details panel sits left of the slim column",
                    "details right=" + detailsRight + " column left=" + c[0].x);
                SelectTool.Instance.Select(null, true);
                yield return Kit.Frames(5);
                r.Check(!slim.gameObject.activeSelf, "the selection ends: the column is full again");
            }
            Transform cell = null;
            for (int i = 0; i < 20 && cell == null; i++)
            {
                Transform t = column.Find("Asteroids/World" + i);
                if (t != null && t.gameObject.activeSelf && t.GetComponent<UnityEngine.UI.Image>().color.a == 0f)
                {
                    cell = t;
                }
            }
            if (r.Require(cell != null, "an asteroid not in view in the column"))
            {
                cell.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return Kit.RealSeconds(2f);
                r.Check(ClusterManager.Instance.activeWorldId != start, "a touch on another asteroid goes there", "active=" + ClusterManager.Instance.activeWorldId);
                CameraController.Instance.ActiveWorldStarWipe(start);
                yield return Kit.RealSeconds(2f);
            }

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

        private static DeckListPanel AlertsPanel()
        {
            object alerts = DeckInput.Mode;
            return alerts?.GetType().GetField("panel", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(alerts) as DeckListPanel;
        }

        /// <summary>The drawn row view showing a row of the list, or null.</summary>
        private static RectTransform RowRect(DeckListPanel list, int row)
        {
            System.Collections.Generic.Dictionary<int, int> viewRow = (System.Collections.Generic.Dictionary<int, int>)typeof(DeckListPanel)
                .GetField("viewRow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(list);
            foreach (System.Collections.Generic.KeyValuePair<int, int> pair in viewRow)
            {
                Transform view = list.Root.Find("Body/Row" + pair.Key);
                if (pair.Value == row && view != null && view.gameObject.activeInHierarchy)
                {
                    return (RectTransform)view;
                }
            }
            return null;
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
                    DeckAlerts.Toggle();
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
    }
}
