// GravitasToolkit SteamDeck, step 6: the material card. Buttons go through KInputController.QueueControllerEvent on a test
// gamepad, as in DeckPlacingTest; the machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: with an Electrolyzer in hand the card shows its power, the material, Overheat first with the headroom, ranks in
// words; R1 steps the material and the card follows; a Tile leads with conductivity and has no overheat; a line of three
// tiles shows its cost; the tile's ranks count the materials the game offers, the overview lists them (all but the one in
// hand can be touched) and a touch picks one; a Wire shows its rating and the factor line; a Steam Turbine shows its gasket line; with nothing in
// hand the card goes.
// arg: "" = all checks; "shot:machine" = an Electrolyzer in hand; "shot:wire" = a wire line of three; "close".
using System.Collections;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using GravitasToolkit.Features.SteamDeck.Hud;
using HarmonyLib;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckMaterialCardTest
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
            harmony = new Harmony("OniTests.DeckMaterialCard");
            harmony.Patch(AccessTools.Method(typeof(InputModuleSwitch), "Update"), prefix: new HarmonyMethod(typeof(DeckMaterialCardTest), nameof(SkipSwitch)));
            harmony.Patch(AccessTools.Method(typeof(GameInputManager), "Update"), postfix: new HarmonyMethod(typeof(DeckMaterialCardTest), nameof(KeepGamepad)));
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
                if (!arg.StartsWith("shot:"))
                {
                    harmony.UnpatchAll("OniTests.DeckMaterialCard");
                    KInputManager.currentControllerIsGamepad = false;
                }
            }
        }

        private static IEnumerator Hold(Report r, string id)
        {
            BuildingDef def = Assets.GetBuildingDef(id);
            if (def == null)
            {
                r.Info(id + " not in this game");
                yield break;
            }
            PlanScreen.Instance.CopyBuildingOrder(def, null);
            yield return Kit.Frames(5);
            Vector3 spot = FreeSpot();
            KInputManager.currentControllerIsGamepad = true;
            DeckCursor.MoveTo(spot);
            KInputManager.virtualCursorPos = new Vector3F(spot.x, spot.y, 0f);
            yield return Kit.Frames(3);
        }

        private static IEnumerator RunInner(string arg, StringBuilder output)
        {
            Report r = new Report("DeckMaterialCard", output);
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

            // A machine.
            yield return Hold(r, "Electrolyzer");
            if (!r.Require(DeckHud.BuildingInHand && DeckMaterialCard.Shown, "Electrolyzer: the card shows", "tool=" + ActiveTool))
            {
                r.Summary();
                yield break;
            }
            string text = DeckMaterialCard.Texts();
            r.Info("machine: " + text);
            r.Check(text.Contains("Electrolyzer") && text.Contains("uses"), "machine: name and power");
            r.Check(text.IndexOf("Overheat Temperature") >= 0 && text.IndexOf("Overheat Temperature") < text.IndexOf("Melting Point"), "machine: overheat first");
            r.Check(text.Contains("to spare") || text.Contains("too hot"), "machine: the headroom");
            r.Check(text.Contains(" of "), "machine: ranks in words");
            if (arg == "shot:machine")
            {
                r.Summary();
                yield break;
            }
            MaterialSelector selector = PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.materialSelectors[0];
            Tag before = selector.CurrentSelectedElement;
            yield return Tap(global::Action.ZoomIn);
            yield return Kit.Frames(2);
            if (selector.CurrentSelectedElement != before)
            {
                string name = selector.CurrentSelectedElement.ProperNameStripLink();
                r.Check(DeckMaterialCard.Texts().Contains(name), "R1: the card follows the material", name);
                yield return Tap(global::Action.ZoomOut);
            }
            else
            {
                r.Info("one material stocked for the Electrolyzer");
            }

            // A tile: conductivity first, no overheat; a line of three costs three.
            yield return Hold(r, "Tile");
            text = DeckMaterialCard.Texts();
            r.Info("tile: " + text);
            r.Check(!text.Contains("Overheat") && text.IndexOf("Thermal Conductivity") >= 0
                && text.IndexOf("Thermal Conductivity") < text.IndexOf("Specific Heat Capacity"), "tile: conductivity first, no overheat");
            selector = PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.materialSelectors[0];
            int offered = DeckPlacing.Candidates(selector).Count;
            r.Check(offered < 2 || text.Contains(" of " + offered), "tile: ranked among the materials the game offers", offered + " offered");
            UnityEngine.UI.Button[] cells = GameObject.Find("GravitasToolkitDeckCard").GetComponentsInChildren<UnityEngine.UI.Button>();
            r.Equal(Mathf.Min(offered, 15) - 1, cells.Length, "tile overview: every material offered, the one in hand lit");
            before = selector.CurrentSelectedElement;
            foreach (UnityEngine.UI.Button cell in cells)
            {
                cell.onClick.Invoke();
                yield return Kit.Frames(2);
                if (selector.CurrentSelectedElement != before)
                {
                    break;
                }
            }
            r.Check(selector.CurrentSelectedElement != before && DeckMaterialCard.Texts().Contains(selector.CurrentSelectedElement.ProperNameStripLink()),
                "tile overview: a touch picks a material", selector.CurrentSelectedElement.ProperNameStripLink());
            selector.TrySelectMaterial(before, PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.activeRecipe);
            yield return Kit.Frames(2);
            yield return Press(global::Action.MouseLeft, true);
            yield return Press(global::Action.MouseLeft, false);
            yield return Tap(global::Action.ManageResearch);
            yield return Tap(global::Action.ManageResearch);
            yield return Kit.Frames(3);
            text = DeckMaterialCard.Texts();
            r.Check(text.Contains("3 × "), "tile line of three: the cost", text);
            yield return Tap(global::Action.MouseRight);
            yield return Kit.Frames(2);

            // A wire: its rating and the factor.
            yield return Hold(r, "Wire");
            if (arg == "shot:wire")
            {
                yield return Press(global::Action.MouseLeft, true);
                yield return Press(global::Action.MouseLeft, false);
                yield return Tap(global::Action.ManageResearch);
                yield return Tap(global::Action.ManageResearch);
                r.Summary();
                yield break;
            }
            text = DeckMaterialCard.Texts();
            r.Info("wire: " + text);
            r.Check(text.Contains("max "), "wire: its rating");
            r.Check(text.Contains("× 1/"), "wire: the factor line");

            // Two ingredients.
            yield return Hold(r, "SteamTurbine2");
            if (DeckHud.BuildingInHand)
            {
                text = DeckMaterialCard.Texts();
                r.Info("turbine: " + text);
                r.Check(text.Contains("+") && text.Contains("× "), "turbine: output and the second ingredient");
            }

            ResetTool();
            yield return Kit.Frames(3);
            r.Check(!DeckMaterialCard.Shown, "nothing in hand: no card");
            r.Summary();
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
