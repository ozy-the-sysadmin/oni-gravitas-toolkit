using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player place build orders with a material the colony does not have enough of yet. The order waits,
    /// as any order whose material ran out does, and Duplicants build it once the material exists. Nothing is free:
    /// the construction site still fetches the full amount.
    ///
    /// The build tools themselves never check stock (BuildTool.PostProcessBuild and BaseUtilityBuildTool only show
    /// the game's "insufficient materials" pop-up). The gate is the build menu:
    ///  - MaterialSelector.IsEnoughMass decides whether a material button can be clicked (and whether
    ///    TrySelectMaterial, used by copy-building, accepts it).
    ///  - ProductInfoScreen.ActivateAppropriateTool hands out the build tool only when PlanScreen says the building
    ///    is buildable, which needs some material of every ingredient in stock (ProductInfoScreen.MaterialsMet).
    ///  - ProductInfoScreen.Update swaps a short material for one in stock every frame.
    ///  - MaterialSelectionPanel hides the priority and rotate buttons while the building lacks materials.
    /// The game has its own switch for this, GenericGameSettings.allowInsufficientMaterialBuild (read through
    /// MaterialSelector.AllowInsufficientMaterialBuild), only set from a developer settings file. It covers the
    /// first and third points but not the second, so a building with no material in stock at all still gets no
    /// tool. We patch the callers instead of setting that flag: the flag is global, would be written back to the
    /// install folder by the game's developer world-generation path, and the one-line getter may be inlined.
    ///
    /// Kept as in the base game: undiscovered materials stay hidden; auto-selection when a building is opened picks
    /// a material in stock (the last one used if it is still in stock), and only when none is enough a discovered one
    /// (the last used, else the most in stock), so the building still comes with a build tool; short materials keep their red amount,
    /// grey icon and the "insufficient" header; the plan menu still greys buildings lacking materials; the pop-up
    /// when an order is placed without enough material. Sandbox and debug instant-build are untouched.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:Tile",
        Summary = "Place build orders before the material is in stock.", IdeaBy = "Cairath", IdeaMod = "Plan Buildings Without Materials")]
    internal sealed class PlanWithoutMaterials : Feature
    {
        private static PlanWithoutMaterials instance;

        /// <summary>True while MaterialSelector.UpdateHeader runs: the header reports real stock.</summary>
        private static bool inHeader;

        public PlanWithoutMaterials()
        {
            instance = this;
        }

        public override string Id => "PlanWithoutMaterials";

        public override string[] ConflictingMods => new[] { "Cairath.PlanBuildingsWithoutMaterials" };

        public override bool IsWanted(Options options) => options.PlanWithoutMaterials;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.IsEnoughMass)),
                nameof(IsEnoughMass_Postfix), "MaterialSelector.IsEnoughMass");
            Prefix(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.UpdateHeader)),
                nameof(UpdateHeader_Prefix), "MaterialSelector.UpdateHeader");
            Finalizer(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.UpdateHeader)),
                nameof(UpdateHeader_Finalizer), "MaterialSelector.UpdateHeader");
            Postfix(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.RefreshToggleContents)),
                nameof(RefreshToggleContents_Postfix), "MaterialSelector.RefreshToggleContents");
            Postfix(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.SetToggleBGImage)),
                nameof(SetToggleBGImage_Postfix), "MaterialSelector.SetToggleBGImage");
            Prefix(AccessTools.Method(typeof(ProductInfoScreen), nameof(ProductInfoScreen.Update)),
                nameof(ProductInfoScreen_Update_Prefix), "ProductInfoScreen.Update");
            Prefix(AccessTools.Method(typeof(ProductInfoScreen), nameof(ProductInfoScreen.ActivateAppropriateTool)),
                nameof(ActivateAppropriateTool_Prefix), "ProductInfoScreen.ActivateAppropriateTool");
            Postfix(AccessTools.Method(typeof(PlanScreen), nameof(PlanScreen.IsDefBuildableForMaterialSelectionPanel)),
                nameof(IsDefBuildableForMaterialSelectionPanel_Postfix), "PlanScreen.IsDefBuildableForMaterialSelectionPanel");
            Postfix(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.AutoSelectAvailableMaterial)),
                nameof(AutoSelectAvailableMaterial_Postfix), "MaterialSelector.AutoSelectAvailableMaterial");
        }

        // The game picks only a material with the full amount in stock; with none, the building opens with nothing chosen
        // and no build tool. Pick a discovered one instead: the last used, else the most in stock, else the first in the
        // game's order.
        private static void AutoSelectAvailableMaterial_Postfix(MaterialSelector __instance, ref bool __result)
        {
            try
            {
                if (__result || !Applies || __instance.activeRecipe == null || DiscoveredResources.Instance == null)
                {
                    return;
                }
                Tag previous = SaveGame.Instance.materialSelectorSerializer.GetPreviousElement(ClusterManager.Instance.activeWorldId,
                    __instance.selectorIndex, __instance.activeRecipe.Result);
                Tag chosen = Tag.Invalid;
                float most = -1f;
                foreach (var pair in __instance.ElementToggles)
                {
                    if (pair.Value == null || !pair.Value.gameObject.activeSelf || !DiscoveredResources.Instance.IsDiscovered(pair.Key))
                    {
                        continue;
                    }
                    if (pair.Key == previous)
                    {
                        chosen = previous;
                        break;
                    }
                    float held = ClusterManager.Instance.activeWorld.worldInventory.GetAmount(pair.Key, includeRelatedWorlds: true);
                    if (held > most || (held == most && __instance.ElementSorterComparison(pair.Key, chosen) < 0))
                    {
                        most = held;
                        chosen = pair.Key;
                    }
                }
                if (chosen.IsValid)
                {
                    __instance.OnSelectMaterial(chosen, __instance.activeRecipe, focusScrollRect: true);
                    __result = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PlanWithoutMaterials.AutoSelect", e);
            }
        }

        /// <summary>Rebuilds an open build card, so its buttons and selection follow the new setting at once.</summary>
        protected override void OnActiveChanged()
        {
            PlanScreen plan = PlanScreen.Instance;
            ProductInfoScreen card = plan != null ? plan.ProductInfoScreen : null;
            if (card == null || card.currentDef == null || !card.gameObject.activeInHierarchy)
            {
                return;
            }
            BuildingDef def = card.currentDef;
            // The same steps PlanScreen.RefreshBuildableStates takes when a building's state changes.
            plan.ignoreToolChangeMessages++;
            try
            {
                card.ClearProduct(deactivateTool: false);
                card.Show();
                card.ConfigureScreen(def);
            }
            finally
            {
                plan.ignoreToolChangeMessages--;
            }
        }

        private static bool Applies => instance.Active && !DebugHandler.InstantBuildMode
            && (Game.Instance == null || !Game.Instance.SandboxModeActive);

        // A discovered material counts as "enough" for clicking and selecting, whatever the stock.
        private static void IsEnoughMass_Postfix(Tag t, ref bool __result)
        {
            try
            {
                if (!__result && !inHeader && instance.Active && DiscoveredResources.Instance != null
                    && DiscoveredResources.Instance.IsDiscovered(t))
                {
                    __result = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PlanWithoutMaterials.IsEnoughMass", e);
            }
        }

        private static void UpdateHeader_Prefix()
        {
            inHeader = true;
        }

        private static Exception UpdateHeader_Finalizer(Exception __exception)
        {
            inHeader = false;
            return __exception;
        }

        // The game colours the amount by IsEnoughMass; put back the red for a short material.
        private static void RefreshToggleContents_Postfix(MaterialSelector __instance)
        {
            try
            {
                if (!Applies)
                {
                    return;
                }
                foreach (var pair in __instance.toggleRefs)
                {
                    MaterialSelector.ToggleRefs refs = pair.Value;
                    if (refs.heldText != null && pair.Key.gameObject.activeSelf && refs.heldMass < __instance.activeMass)
                    {
                        refs.heldText.color = Constants.NEGATIVE_COLOR;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PlanWithoutMaterials.RefreshToggleContents", e);
            }
        }

        // A short material keeps its grey icon but not the "disabled" button look, as with the game's own switch.
        private static void SetToggleBGImage_Postfix(MaterialSelector __instance, KToggle toggle, MaterialSelector.ToggleRefs refs)
        {
            try
            {
                if (Applies && toggle != __instance.selectedToggle && refs != null && refs.imageToggleState != null
                    && refs.imageToggleState.currentState == ImageToggleState.State.Disabled
                    && DiscoveredResources.Instance.IsDiscovered(refs.elem))
                {
                    refs.imageToggleState.SetInactive();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PlanWithoutMaterials.SetToggleBGImage", e);
            }
        }

        // The base game swaps a short material for one in stock every frame; keep the player's choice.
        private static bool ProductInfoScreen_Update_Prefix()
        {
            return !instance.Active;
        }

        // Hand out the build tool when the only thing missing is material.
        private static bool ActivateAppropriateTool_Prefix(ProductInfoScreen __instance, BuildingDef def)
        {
            try
            {
                if (!instance.Active || def == null)
                {
                    return true;
                }
                PlanScreen.RequirementsState state;
                if (PlanScreen.Instance != null)
                {
                    state = PlanScreen.Instance.GetBuildableState(def);
                }
                else if (BuildMenu.Instance != null)
                {
                    state = BuildMenu.Instance.BuildableState(def);
                }
                else
                {
                    return true;
                }
                if (state == PlanScreen.RequirementsState.Materials && __instance.materialSelectionPanel.AllSelectorsSelected()
                    && __instance.facadeSelectionPanel.SelectedFacade != null)
                {
                    __instance.onElementsFullySelected?.Invoke();
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PlanWithoutMaterials.ActivateAppropriateTool", e);
            }
            return true;
        }

        // Shows the priority and rotate buttons for a building that lacks only material.
        private static void IsDefBuildableForMaterialSelectionPanel_Postfix(ref MaterialSelectionPanel.BuildableState __result)
        {
            if (__result == MaterialSelectionPanel.BuildableState.Forbidden_InsufficientResources && instance.Active)
            {
                __result = MaterialSelectionPanel.BuildableState.Allowed;
            }
        }
    }
}
