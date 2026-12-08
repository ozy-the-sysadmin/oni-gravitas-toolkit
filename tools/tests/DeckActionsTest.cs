// GravitasToolkit SteamDeck, step 4: something selected. Buttons go through KInputController.QueueControllerEvent on a
// test gamepad, as in SteamDeckTest; the machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: R5 tap on a selected Storage Bin opens its Actions (Priority, the game's own buttons, Next, More; at most eight);
// L1 / R1 on Priority change the bin's priority at once; More holds Codex and B comes back; Next selects another bin;
// an R5 hold opens the same wheel and its release in the centre keeps it open; the D-pad goes into the settings (a ring
// on a control, the D-pad walks, A ticks, B goes back to the selection); L4 tapped copies the selected building, held
// starts the game's Copy Settings; an R5 hold over the world with nothing selected opens the Actions of what is under the
// cursor, or the cell's ring.
// arg: "" = all checks; "shot:actions" | "shot:more" | "shot:focus" | "shot:cell" = leave that open; "close".
using System.Collections;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using GravitasToolkit.Features.SteamDeck.Hud;
using HarmonyLib;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckActionsTest
    {
        private static KInputController pad;
        private static Harmony harmony;

        private static void KeepGamepad()
        {
            KInputManager.currentControllerIsGamepad = true;
        }

        private static bool SkipSwitch() => false;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            harmony = new Harmony("OniTests.DeckActions");
            harmony.Patch(AccessTools.Method(typeof(GameInputManager), "Update"), postfix: new HarmonyMethod(typeof(DeckActionsTest), nameof(KeepGamepad)));
            harmony.Patch(AccessTools.Method(typeof(InputModuleSwitch), "Update"), prefix: new HarmonyMethod(typeof(DeckActionsTest), nameof(SkipSwitch)));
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
                DeckInput.CameraStickOverride = null;
                if (!arg.StartsWith("shot:"))
                {
                    harmony.UnpatchAll("OniTests.DeckActions");
                    KInputManager.currentControllerIsGamepad = false;
                }
            }
        }

        private static IEnumerator RunInner(string arg, StringBuilder output)
        {
            Report r = new Report("DeckActions", output);
            SteamDeck.ForceDeck(true);
            SetOpt("SteamDeckHud=true", null);
            SetOpt("SteamDeckPanels=true", null);
            pad = new KInputController(true);
            pad.inputHandler = Global.GetInputManager().GetDefaultController().inputHandler;
            yield return Kit.Frames(5);
            DeckInput.Open(null);
            ToolMenu.Instance.ClearSelection();
            SelectTool.Instance.Activate();
            SelectTool.Instance.Select(null, true);
            yield return Kit.Frames(3);
            if (arg == "close")
            {
                r.Summary();
                yield break;
            }
            Vector3 spot = FreeSpot();
            KInputManager.currentControllerIsGamepad = true;
            KInputManager.virtualCursorPos = new Vector3F(spot.x, spot.y, 0f);
            yield return Kit.Frames(2);

            if (arg == "shot:cell")
            {
                yield return Hold(global::Action.ManageDiagnostics);
                r.Check(DeckInput.Mode is ActionsWheel, "R5 hold over the world: an Actions wheel", "mode=" + DeckInput.Mode);
                r.Summary();
                yield break;
            }

            GameObject bin = Find("StorageLocker", null);
            if (!r.Require(bin != null, "a Storage Bin on the asteroid"))
            {
                r.Summary();
                yield break;
            }
            SelectTool.Instance.Select(bin.GetComponent<KSelectable>(), true);
            yield return Kit.Frames(5);

            if (arg == "shot:focus")
            {
                yield return Tap(global::Action.ManageStarmap);
                yield return Tap(global::Action.ManageStarmap);
                yield return Kit.RealSeconds(0.3f);
                r.Check(DeckInput.Mode is DeckFocus, "focus open");
                r.Summary();
                yield break;
            }

            yield return Tap(global::Action.ManageDiagnostics);
            ActionsWheel wheel = DeckInput.Mode as ActionsWheel;
            if (!r.Require(wheel != null, "R5 tap with a bin selected: its Actions", "mode=" + DeckInput.Mode))
            {
                r.Summary();
                yield break;
            }
            var items = wheel.View.Items;
            StringBuilder names = new StringBuilder();
            foreach (WheelItem item in items)
            {
                names.Append(item.Label ?? item.Name).Append(" | ");
            }
            r.Info("first ring: " + names);
            r.Check(items.Count <= 8, "at most eight slots", "count=" + items.Count);
            r.Equal(-1, wheel.View.Hot, "opens with nothing aimed");
            int priority = SlotOf(wheel, i => "priority".Equals(i.Id));
            int more = SlotOf(wheel, i => "more".Equals(i.Id));
            int deconstruct = SlotOf(wheel, i => i.Name == UiText.Plain(STRINGS.UI.USERMENUACTIONS.DECONSTRUCT.NAME));
            int next = SlotOf(wheel, i => i.Label == (string)DeckText.NEXT);
            r.Check(priority >= 0 && more >= 0 && deconstruct >= 0, "Priority, Deconstruct and More are there",
                "priority=" + priority + " deconstruct=" + deconstruct + " more=" + more);
            r.Check(SlotOf(wheel, i => i.Name == (string)DeckText.SETTINGS) >= 0, "Settings is there (the bin has a filter)");
            if (arg == "shot:actions")
            {
                yield return SteerTo(wheel, priority);
                r.Summary();
                yield break;
            }

            Prioritizable prioritizable = bin.GetComponent<Prioritizable>();
            PrioritySetting saved = prioritizable.GetMasterPriority();
            prioritizable.SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 5));
            yield return SteerTo(wheel, priority);
            yield return Tap(global::Action.ZoomIn);
            r.Equal(6, prioritizable.GetMasterPriority().priority_value, "R1 on Priority: the bin's priority 6");
            yield return Tap(global::Action.ZoomOut);
            yield return Tap(global::Action.ZoomOut);
            r.Equal(4, prioritizable.GetMasterPriority().priority_value, "L1 twice: 4");
            prioritizable.SetMasterPriority(saved);
            r.Check(DeckInput.Mode == wheel, "the wheel stays while L1 / R1 change it");

            yield return SteerTo(wheel, more);
            yield return Tap(global::Action.MouseLeft);
            r.Check(DeckInput.Mode == wheel && wheel.View.Items.Count > 0, "A on More: the More ring");
            r.Check(SlotOf(wheel, i => i.Label == (string)DeckText.CODEX) >= 0, "More: Codex");
            if (arg == "shot:more")
            {
                r.Summary();
                yield break;
            }
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckInput.Mode == wheel && SlotOf(wheel, i => "more".Equals(i.Id)) >= 0, "B in More: back to the first ring");
            yield return Tap(global::Action.MouseRight);
            r.Check(DeckInput.Mode == null, "B: closed");
            r.Check(SelectTool.Instance.selected == bin.GetComponent<KSelectable>(), "the bin is still selected");

            if (next >= 0)
            {
                yield return Tap(global::Action.ManageDiagnostics);
                wheel = DeckInput.Mode as ActionsWheel;
                yield return SteerTo(wheel, next);
                yield return Tap(global::Action.MouseLeft);
                KSelectable now = SelectTool.Instance.selected;
                r.Check(now != null && now.gameObject != bin && now.PrefabID() == bin.PrefabID(), "Next: another Storage Bin selected",
                    "selected=" + now?.name);
                SelectTool.Instance.Select(bin.GetComponent<KSelectable>(), true);
                yield return Kit.Frames(3);
            }
            else
            {
                r.Info("only one Storage Bin: no Next");
            }

            // R5 held, released in the centre: the wheel stays.
            yield return Hold(global::Action.ManageDiagnostics);
            r.Check(DeckInput.Mode is ActionsWheel, "R5 hold: the Actions");
            yield return Press(global::Action.ManageDiagnostics, false);
            r.Check(DeckInput.Mode is ActionsWheel, "released in the centre: it stays open");
            yield return Tap(global::Action.ManageDiagnostics);
            r.Check(DeckInput.Mode == null, "R5 again: closed");

            // Settings focus.
            yield return Tap(global::Action.ManageStarmap);
            DeckFocus focus = DeckInput.Mode as DeckFocus;
            if (r.Require(focus != null && focus.Current != null, "D-pad with a selection: into the settings", "mode=" + DeckInput.Mode))
            {
                RectTransform first = focus.Current;
                r.Info("focus on " + first.name + " under " + first.parent?.name);
                yield return Tap(global::Action.ManageStarmap);
                r.Check(focus.Current != first, "D-pad down: the next control", focus.Current?.name);
                yield return Tap(global::Action.ManageSkills);
                r.Check(focus.Current != null && focus.Current.parent == first.parent, "D-pad up: back to the tab row (the tab nearest in x)", focus.Current?.name);
                yield return Tap(global::Action.MouseRight);
                r.Check(DeckInput.Mode == null, "B: focus ends");
                r.Check(SelectTool.Instance.selected == bin.GetComponent<KSelectable>(), "B in focus: the selection stays");
            }

            // L4: copy (tap), Copy Settings (hold).
            yield return Tap(global::Action.CopyBuilding);
            r.Check(PlayerController.Instance.ActiveTool is BuildTool, "L4 tap: a copy in hand", "tool=" + PlayerController.Instance.ActiveTool?.name);
            ToolMenu.Instance.ClearSelection();
            SelectTool.Instance.Activate();
            SelectTool.Instance.Select(bin.GetComponent<KSelectable>(), true);
            yield return Kit.Frames(3);
            yield return Hold(global::Action.CopyBuilding);
            yield return Press(global::Action.CopyBuilding, false);
            r.Check(PlayerController.Instance.ActiveTool is CopySettingsTool, "L4 hold: Copy Settings", "tool=" + PlayerController.Instance.ActiveTool?.name);
            ToolMenu.Instance.ClearSelection();
            SelectTool.Instance.Activate();
            SelectTool.Instance.Select(null, true);
            yield return Kit.Frames(3);

            // Nothing selected: an R5 hold over the world.
            yield return Hold(global::Action.ManageDiagnostics);
            wheel = DeckInput.Mode as ActionsWheel;
            r.Check(wheel != null, "R5 hold over the world: an Actions wheel", "mode=" + DeckInput.Mode);
            if (wheel != null)
            {
                r.Info("over the world: " + (SelectTool.Instance.selected != null ? SelectTool.Instance.selected.name : "the cell") + ", " + wheel.View.Items.Count + " slots");
            }
            yield return Press(global::Action.ManageDiagnostics, false);
            yield return Tap(global::Action.MouseRight);
            DeckInput.Open(null);
            SelectTool.Instance.Select(null, true);
            r.Summary();
        }

        private static GameObject Find(string prefab, GameObject except)
        {
            int world = ClusterManager.Instance.activeWorldId;
            foreach (BuildingComplete building in Components.BuildingCompletes.Items)
            {
                if (building != null && building.gameObject != except && building.PrefabID().Name == prefab && building.GetMyWorldId() == world)
                {
                    return building.gameObject;
                }
            }
            return null;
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

        private static IEnumerator SteerTo(WheelMode wheel, int index)
        {
            // The Actions wheel leaves the cursor free: the right stick aims.
            float a = wheel.View.AngleOf(index) * Mathf.Deg2Rad;
            DeckInput.CameraStickOverride = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            yield return Kit.Frames(3);
            DeckInput.CameraStickOverride = Vector2.zero;
            yield return Kit.Frames(1);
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
            yield return Kit.Frames(2);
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
    }
}
