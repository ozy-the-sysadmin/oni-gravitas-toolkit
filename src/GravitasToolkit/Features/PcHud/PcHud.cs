using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The PC interface: the colony's HUD redrawn for mouse and keyboard in themed panels (documentation/pc-hud.md).
    /// Time and colony readouts with the alerts top-left, the management screens and the asteroid's column top-right, the
    /// build search with its categories, the overlays and the tools along the bottom, and a card for the building in
    /// hand. Every list comes from the game's live lists (plan categories, overlay toggles, tools, management screens,
    /// meters), so what another mod adds joins in and what is missing leaves no hole. The look is data
    /// (<see cref="PcTheme"/>, Themes/*.json). The game's own pieces are shrunk while it is up and come back intact when it
    /// goes; only what the player pins and the rules set in its windows are saved with the colony. Stands down while the Steam Deck's compact interface is up.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_category_utilities|sprite:icon_action_dig",
        Summary = "A new colony interface for mouse and keyboard: themed panels built from the game's own lists.", Stage = FeatureStage.Alpha)]
    internal sealed class PcHud : Feature
    {
        private static PcHud instance;

        public PcHud()
        {
            instance = this;
        }

        public override string Id => "PcHud";

        public override bool IsWanted(Options options) => options.PcHud;

        /// <summary>The interface should be up: on, and neither the Steam Deck's compact interface nor the blueprint edit room is.</summary>
        public static bool Serves => instance != null && instance.Active && !DeckHudWanted && !Blueprints.BpEditRoom.IsOpen;

        private static bool DeckHudWanted => SteamDeck.SteamDeck.Serves && Options.Instance.SteamDeckHud;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(PlanScreen), nameof(PlanScreen.GetTooltipForRequirementsState)),
                nameof(GetTooltipForRequirementsState_Postfix), "PlanScreen.GetTooltipForRequirementsState");
            PrefabComponents.KeepOnSaveGame<CritterInventoryPins>();
            Postfix(AccessTools.Method(typeof(PrioritizeTool), nameof(PrioritizeTool.OnActivateTool)), nameof(PrioritizeSized_Postfix), "PrioritizeTool.OnActivateTool");
            Postfix(AccessTools.Method(typeof(PrioritizeTool), nameof(PrioritizeTool.OnDeactivateTool)), nameof(PrioritizeSized_Postfix), "PrioritizeTool.OnDeactivateTool");
            Prefix(AccessTools.Method(typeof(TableScreen), nameof(TableScreen.ScreenUpdate)), nameof(ScreenUpdate_Prefix), "TableScreen.ScreenUpdate");
            Postfix(AccessTools.Method(typeof(Immigration), nameof(Immigration.ApplyDefaultPersonalPriorities)),
                nameof(ApplyDefaultPersonalPriorities_Postfix), "Immigration.ApplyDefaultPersonalPriorities");
            Postfix(AccessTools.Method(typeof(HoverTextScreen), nameof(HoverTextScreen.Update)), nameof(HoverTextScreenUpdate_Postfix), "HoverTextScreen.Update");
            Postfix(AccessTools.Method(typeof(ResearchScreen), nameof(ResearchScreen.ZoomToTech)), nameof(ZoomToTech_Postfix), "ResearchScreen.ZoomToTech");
            Postfix(AccessTools.Method(typeof(ResearchEntry), nameof(ResearchEntry.ResearchCompleted)), nameof(ResearchCompleted_Postfix), "ResearchEntry.ResearchCompleted");
            Prefix(AccessTools.Method(typeof(NotificationScreen), nameof(NotificationScreen.ShowMessage)), nameof(ShowMessage_Prefix), "NotificationScreen.ShowMessage");
            Postfix(AccessTools.Method(typeof(NotificationScreen), nameof(NotificationScreen.ShowMessage)), nameof(ShowMessage_Postfix), "NotificationScreen.ShowMessage");
            Postfix(AccessTools.Method(typeof(PauseScreen), nameof(PauseScreen.OnShow)), nameof(PopupShown_Postfix), "PauseScreen.OnShow");
            Postfix(AccessTools.Method(typeof(ImmigrantScreen), nameof(ImmigrantScreen.OnShow)), nameof(PopupShown_Postfix), "ImmigrantScreen.OnShow");
            // Every use of it sets a header first.
            Postfix(AccessTools.Method(typeof(InfoDialogScreen), nameof(InfoDialogScreen.SetHeader)), nameof(InfoDialog_Postfix), "InfoDialogScreen.SetHeader");
            Postfix(AccessTools.Method(typeof(ConfirmDialogScreen), nameof(ConfirmDialogScreen.PopupConfirmDialog)), nameof(PopupConfirmDialog_Postfix), "ConfirmDialogScreen.PopupConfirmDialog");
            Prefix(AccessTools.Method(typeof(ReportScreen), nameof(ReportScreen.ScreenUpdate)), nameof(ReportScreenUpdate_Prefix), "ReportScreen.ScreenUpdate");
            Prefix(AccessTools.Method(typeof(ReportScreen), nameof(ReportScreen.ShowReport)), nameof(ShowReport_Prefix), "ReportScreen.ShowReport");
            Prefix(AccessTools.Method(typeof(CodexScreen), nameof(CodexScreen.ChangeArticle)), nameof(ChangeArticle_Prefix), "CodexScreen.ChangeArticle");
            Prefix(AccessTools.Method(typeof(CodexScreen), nameof(CodexScreen.FocusContainer)), nameof(FocusContainer_Prefix), "CodexScreen.FocusContainer");
            Postfix(AccessTools.Method(typeof(ManagementMenu), nameof(ManagementMenu.ToggleScreen)), nameof(ToggleScreen_Postfix), "ManagementMenu.ToggleScreen");
            PrefabComponents.KeepOnSaveGame<PcPlantPins>();
            PrefabComponents.KeepOnSaveGame<PcPriorityRules>();
            PrefabComponents.KeepOnSaveGame<PcFoodRules>();
            Ticker.Start();
            Ticker.Update += PcHudLayer.Tick;
            ForgetOnSceneLoad(PcHudLayer.OnSceneLeft);
            ForgetOnSceneLoad(PcPopups.OnSceneLeft);
            ForgetOnSceneLoad(PcResearchNotice.Drop);
            ForgetOnSceneLoad(PcPriorityLevels.Forget);
            ForgetOnSceneLoad(PcFood.Forget);
        }

        /// <summary>A game table one of our windows stands for is not filled: it stays marked to be, for when ours are gone.</summary>
        private static bool ScreenUpdate_Prefix(TableScreen __instance)
        {
            try
            {
                return !PcWindows.Replaces(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.TableScreen", e);
                return true;
            }
        }

        private static void ZoomToTech_Postfix(string techID)
        {
            try
            {
                PcWindows.ShowResearch(techID);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.ZoomToTech", e);
            }
        }

        /// <summary>A research is done: not one that the save says is (<paramref name="notify"/> false).</summary>
        private static void ResearchCompleted_Postfix(ResearchEntry __instance, bool notify)
        {
            try
            {
                if (notify && Serves)
                {
                    PcResearchNotice.Done(__instance.targetTech);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.ResearchNotice", e);
            }
        }

        /// <summary>A finished research has no message window: it opens Research on it, when that can open.</summary>
        private static bool ShowMessage_Prefix(MessageNotification mn)
        {
            try
            {
                return !Serves || !PcMessages.OpenResearch(mn);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.ResearchMessage", e);
                return true;
            }
        }

        private static void ShowMessage_Postfix(NotificationScreen __instance, MessageNotification mn, bool __runOriginal)
        {
            if (__runOriginal && Serves)
            {
                PcMessages.Show(__instance.messageDialog, mn.message);
            }
        }

        /// <summary>The Priority tool gives the game's row of priorities a size each time it is taken up or put away.</summary>
        private static void PrioritizeSized_Postfix()
        {
            try
            {
                if (Serves)
                {
                    PcHudLayer.KeepHidden(ToolMenu.Instance.PriorityScreen);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.PrioritizeSized", e);
            }
        }

        private static void PopupShown_Postfix()
        {
            try
            {
                if (Serves)
                {
                    PcPopups.Now();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Popup", e);
            }
        }

        private static void PopupConfirmDialog_Postfix(ConfirmDialogScreen __instance)
        {
            try
            {
                if (Serves)
                {
                    PcPopups.Ask(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Question", e);
            }
        }

        private static void InfoDialog_Postfix(InfoDialogScreen __instance)
        {
            try
            {
                if (Serves)
                {
                    PcPopups.Tell(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Question", e);
            }
        }

        /// <summary>The hidden screen would write its lines again every frame.</summary>
        private static bool ReportScreenUpdate_Prefix(ReportScreen __instance)
        {
            try
            {
                return !PcWindows.Replaces(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.ReportScreen", e);
                return true;
            }
        }

        private static bool ShowReport_Prefix(ReportScreen __instance, int day)
        {
            try
            {
                if (!PcWindows.Replaces(__instance))
                {
                    return true;
                }
                PcWindows.ShowReport(day);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.ShowReport", e);
                return true;
            }
        }

        /// <summary>
        /// Every link and button of the game that opens an article ends here. The hidden screen does not lay the article out,
        /// nor its list of every article, which it makes the first time.
        /// </summary>
        private static bool ChangeArticle_Prefix(CodexScreen __instance, string id, bool playClickSound)
        {
            try
            {
                if (!PcWindows.Replaces(__instance))
                {
                    return true;
                }
                if (playClickSound)
                {
                    KMonoBehaviour.PlaySound(GlobalAssets.GetSound("HUD_Click"));
                }
                PcWindows.ShowArticle(id);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.ChangeArticle", e);
                return true;
            }
        }

        private static bool FocusContainer_Prefix(CodexScreen __instance, ContentContainer target)
        {
            try
            {
                if (!PcWindows.Replaces(__instance))
                {
                    return true;
                }
                PcWindows.ShowPart(target);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.FocusContainer", e);
                return true;
            }
        }

        private static void ToggleScreen_Postfix()
        {
            try
            {
                PcWindows.FillDatabase();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.FillDatabase", e);
            }
        }

        private static void HoverTextScreenUpdate_Postfix(HoverTextScreen __instance)
        {
            try
            {
                if (Serves)
                {
                    PcHoverCard.AfterGame(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.HoverCard", e);
            }
        }

        private static void ApplyDefaultPersonalPriorities_Postfix(GameObject minion)
        {
            try
            {
                if (Serves)
                {
                    PcPriorityLevels.Arrived(minion);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Arrival", e);
            }
        }

        /// <summary>
        /// One material short, the game lists every ingredient as missing ("Missing resources", then a line for each). The
        /// lines of those in stock are taken out, by the test that called the building short (ProductInfoScreen.MaterialsMet).
        /// </summary>
        private static void GetTooltipForRequirementsState_Postfix(BuildingDef def, PlanScreen.RequirementsState state, ref string __result)
        {
            try
            {
                if (!Serves || state != PlanScreen.RequirementsState.Materials || __result == null
                    || Game.Instance.SandboxModeActive || DebugHandler.InstantBuildMode)
                {
                    return;
                }
                List<Recipe.Ingredient> ingredients = def.CraftRecipe.Ingredients;
                string[] lines = __result.Split('\n');
                if (lines.Length != ingredients.Count + 1)
                {
                    return;
                }
                StringBuilder missing = new StringBuilder(lines[0]);
                bool any = false;
                for (int i = 0; i < ingredients.Count; i++)
                {
                    if (MaterialSelectionPanel.Filter(ingredients[i].tag).kgAvailable < ingredients[i].amount)
                    {
                        missing.Append('\n').Append(lines[i + 1]);
                        any = true;
                    }
                }
                // The state is read a moment before: everything may have come in since.
                if (any)
                {
                    __result = missing.ToString();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.MissingResources", e);
            }
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                PcHudLayer.Forget();
                PcResearchNotice.Drop();
                ToggleScreen_Postfix();
            }
        }
    }
}
