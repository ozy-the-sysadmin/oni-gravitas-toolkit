// Steps for the specs of RandomLooks (the Randomise Looks drag tool) and PcHud (the PC interface). They drive the
// game's tool bar and the PC interface's build search as a click and the keyboard do.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OniTests.Acceptance;
using TMPro;
using UnityEngine;
using Database;
using PcUi = GravitasToolkit.Features.PcHud;
using Looks = GravitasToolkit.Features.RandomLooks;

namespace OniTests
{
    public static class LooksHudSpecsSteps
    {
        private const string DefaultLook = "DEFAULT_FACADE";

        private static string Plain(BuildingDef def) => Names.Plain(def.Name);

        private static string LookOf(GameObject go)
        {
            string f = go.GetComponent<BuildingFacade>().CurrentFacade;
            return string.IsNullOrEmpty(f) ? DefaultLook : f;
        }

        private static void SelectToolBack()
        {
            if (PlayerController.Instance != null && SelectTool.Instance != null) PlayerController.Instance.ActivateTool(SelectTool.Instance);
        }

        private static string ActiveTool => PlayerController.Instance.ActiveTool == null ? "none" : PlayerController.Instance.ActiveTool.GetType().Name;

        // ---------------------------------------------------------------- Randomise Looks

        /// <summary>The default look and the building's looks the account can use (what the Blueprint tab offers).</summary>
        private static List<string> UsableLooks(BuildingDef def)
        {
            var list = new List<string> { DefaultLook };
            if (def.AvailableFacades != null)
                foreach (string id in def.AvailableFacades)
                {
                    BuildingFacadeResource r = Db.GetBuildingFacades().TryGet(id);
                    if (r != null && r.IsUnlocked() && !list.Contains(id)) list.Add(id);
                }
            return list;
        }

        /// <summary>
        /// The test Steam owns no blueprints: when the account has only the default look for the building, the All skins
        /// option is turned on for the scenario (every base-game blueprint usable), and put back after.
        /// </summary>
        [Given("the account can use more than one look for the {building}")]
        public static void SeveralLooks(BuildingDef def)
        {
            ScenarioContext.SetupOnly("making looks usable");
            if (UsableLooks(def).Count < 2)
            {
                AcceptanceMod mod = ScenarioContext.Mod ?? throw new Exception("the mod has no AcceptanceMod class");
                bool was = mod.GetOption("AllSkins");
                ScenarioContext.OnCleanup(() => mod.SetOption("AllSkins", was));
                mod.SetOption("AllSkins", true);
                ScenarioContext.Note("All skins turned on for the scenario");
            }
            List<string> looks = UsableLooks(def);
            if (looks.Count < 2) throw new Exception("the account can use only the default look of the " + Plain(def));
            ScenarioContext.Note("usable looks of the " + Plain(def) + ": " + string.Join(", ", looks.ToArray()));
        }

        /// <summary>
        /// Clicks the Randomise Looks button in the game's tool bar (KToggle.Click, as the mouse does), then drags the
        /// tool from the lab's bottom-left free cell to its top-right one (the drag tool's own mouse down, move and up).
        /// Each named building's look before the drag is kept for the Then steps.
        /// </summary>
        [When("the player drags the Randomise Looks tool over the lab")]
        public static IEnumerator DragsRandomLooks()
        {
            var before = new Dictionary<string, string>();
            foreach (KeyValuePair<string, GameObject> kv in ScenarioContext.Objects)
                if (kv.Value != null && kv.Value.GetComponent<BuildingFacade>() != null) before[kv.Key] = LookOf(kv.Value);
            ScenarioContext.Values["looks before the drag"] = before;
            ScenarioContext.OnCleanup(() =>
            {
                if (KScreenManager.Instance != null) KScreenManager.Instance.SetEventSystemEnabled(true);
                if (ToolMenu.Instance != null) ToolMenu.Instance.ClearSelection();
                SelectToolBack();
            });
            ToolMenu menu = Expect.NotNull(ToolMenu.Instance, "the tool bar");
            ToolMenu.ToolCollection collection = menu.basicTools.FirstOrDefault(c => c.tools != null && c.tools.Any(t => t.toolName == Looks.RandomLooksTool.ToolName));
            Expect.That(collection != null && collection.toggle != null && collection.toggle.activeInHierarchy, "the tool bar shows no Randomise Looks button");
            KToggle button = collection.toggle.GetComponent<KToggle>();
            OniProbe.VirtualInput.WithFocus(() => { button.Click(); return true; });
            yield return Kit.Frames(5);
            DragTool tool = PlayerController.Instance.ActiveTool as Looks.RandomLooksTool;
            Expect.That(tool != null, "the Randomise Looks button put " + ActiveTool + " in hand");
            Vector3 from = Grid.CellToPosCCC(Lab.Cell(1, 1), Grid.SceneLayer.Move);
            Vector3 to = Grid.CellToPosCCC(Lab.Cell(Lab.W - 2, Lab.H - 2), Grid.SceneLayer.Move);
            tool.OnLeftClickDown(from);
            yield return Kit.Frames(2);
            tool.OnMouseMove(to);
            yield return Kit.Frames(2);
            tool.OnLeftClickUp(to);
            yield return Kit.Frames(10);
        }

        [Then("the {building} has a look other than the one it had")]
        public static IEnumerator HasOtherLook(BuildingDef def)
        {
            string name = "the " + Plain(def);
            GameObject go = ScenarioContext.Get(name);
            var before = (Dictionary<string, string>)ScenarioContext.Values["looks before the drag"];
            string was = before[name];
            yield return Wait.Until(() => LookOf(go) != was, 5f, name + " to take another look (it still has " + was + ")");
            ScenarioContext.Note(name + ": " + was + " -> " + LookOf(go));
        }

        // ---------------------------------------------------------------- the PC interface

        private static Transform PcInterface() =>
            GameScreenManager.Instance != null ? GameScreenManager.Instance.ssOverlayCanvas.transform.Find("GravitasToolkitPcHud") : null;

        /// <summary>The colony remembers the last material picked per building and world: put back what it was.</summary>
        private static void KeepMaterialChoices(BuildingDef def)
        {
            Recipe recipe = def.CraftRecipe;
            MaterialSelectorSerializer serializer = SaveGame.Instance != null ? SaveGame.Instance.materialSelectorSerializer : null;
            if (recipe == null || recipe.Ingredients == null || serializer == null) return;
            int world = ClusterManager.Instance.activeWorldId;
            var before = new List<Tag>();
            for (int i = 0; i < recipe.Ingredients.Count; i++) before.Add(serializer.GetPreviousElement(world, i, recipe.Result));
            ScenarioContext.OnCleanup(() =>
            {
                for (int i = 0; i < before.Count; i++)
                {
                    if (before[i].IsValid) serializer.SetSelectedElement(world, i, recipe.Result, before[i]);
                    else
                    {
                        List<Dictionary<Tag, Tag>> list = serializer.previouslySelectedElementsPerWorld[world];
                        if (list != null && list.Count > i) list[i].Remove(recipe.Result);
                    }
                }
            });
        }

        /// <summary>
        /// Clicks the PC interface's build search field, types the text into it and presses Enter (the field's submit,
        /// which takes the first match). The build menu is closed and the selection tool back after the scenario.
        /// </summary>
        [When("the player searches the PC interface's build bar for {string} and presses Enter")]
        public static IEnumerator SearchesBuildBar(string text)
        {
            KeepMaterialChoices(Names.Building(text));
            yield return Wait.Until(() => PcInterface() != null && PcInterface().gameObject.activeInHierarchy, 5f, "the PC interface on screen");
            TMP_InputField field = null;
            ScenarioContext.OnCleanup(() =>
            {
                if (field != null && field.isFocused) field.DeactivateInputField();
                if (PlanScreen.Instance != null)
                {
                    PlanScreen.Instance.CloseRecipe(false);
                    PlanScreen.Instance.CloseCategoryPanel(false);
                }
                SelectToolBack();
            });
            // The interface rebuilds itself within half a second of a change it watches (sandbox switched on just now
            // changes the tools): the field is taken once the same one has stayed for a second.
            PcUi.PcButton pill = null, seen = null;
            float since = Time.unscaledTime;
            yield return Wait.Until(() =>
            {
                Transform hud = PcInterface();
                pill = hud == null ? null : hud.GetComponentsInChildren<PcUi.PcButton>(false).FirstOrDefault(b => b.name == "Search");
                if (pill == null || pill != seen)
                {
                    seen = pill;
                    since = Time.unscaledTime;
                }
                return pill != null && Time.unscaledTime - since >= 1f;
            }, 8f, "a build search field in the PC interface");
            field = Expect.NotNull(pill.GetComponentInChildren<TMP_InputField>(true), "a text field in the build search");
            var click = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, clickCount = 1, pointerPress = pill.gameObject };
            OniProbe.VirtualInput.WithFocus(() => { pill.OnPointerClick(click); return true; });
            yield return Kit.Frames(3);
            field.text = text;
            yield return Kit.Frames(3);
            field.onSubmit.Invoke(field.text);
            yield return Kit.Frames(10);
        }

        /// <summary>The building's build tool is active, holding it: a click on the map would place it.</summary>
        [Then("the {building} is in hand")]
        public static void BuildingInHand(BuildingDef def)
        {
            InterfaceTool tool = PlayerController.Instance.ActiveTool;
            BuildingDef held = tool is BuildTool build ? build.def : tool is BaseUtilityBuildTool utility ? utility.def : null;
            Expect.That(held == def, "the tool in hand is " + ActiveTool + (held != null ? " holding the " + Plain(held) : "") + "; want the " + Plain(def));
        }
    }
}
