using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Klei.CustomSettings;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeGeneration
{
    /// <summary>Where the Customize button appears on Duplicant cards.</summary>
    public enum DupeEditingMode
    {
        [PeterHan.PLib.Options.Option("Never", "No Customize button.")]
        Never,

        [PeterHan.PLib.Options.Option("At colony start only", "On the cards of the new colony's starting Duplicants.")]
        ColonyStart,

        [PeterHan.PLib.Options.Option("At colony start and the Printing Pod", "Also on the Duplicants the Printing Pod offers.")]
        ColonyStartAndPod,
    }

    /// <summary>
    /// Duplicant generation settings, in parts that each stay inactive until the player uses them:
    ///  - The Duplicant customiser (start screen and/or Printing Pod, per option): a points model of the card's
    ///    Duplicant (Features\DupeGeneration\Dupe*.cs, entry points in DupeCustomiser) and hooks where its UI attaches to the
    ///    cards. An edit writes the card's MinionStartingStats only, so the printed Duplicant is built by the game's own
    ///    MinionStartingStats.Apply and holds nothing of the mod. An untouched card is the game's roll.
    ///  - The colony-start points rule (DupeStartPoints, own setting): starting Duplicants rebuilt from a number of points.
    ///  - Choosing a care package among those the pod could offer right now (own option, off by default).
    ///  - Rerolling at the Printing Pod. The cards already have the start screen's reroll button and filters;
    ///    ImmigrantScreen.Initialize hides them. The feature shows them again, makes the reroll generate a pod
    ///    Duplicant (CharacterContainer.Reshuffle always passes is_starter: true) and wires the care package
    ///    card's reroll button, which the game never wires.
    ///  - The number of Duplicant and care package choices the pod offers, by replacing
    ///    CharacterSelectionController.InitializeContainers for the pod when a count is set.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:ui_duplicant_minion_selection", Tags = FeatureTags.ChangesBalance, Title = "Duplicant editing and Printing Pod", Summary = "Customize Duplicants on their cards within the points their roll is worth, and change what the Printing Pod offers.", IdeaBy = "Ony", IdeaMod = "DGSM - Duplicants Generation Settings Manager")]
    internal sealed class DupeGenerationFeature : Feature
    {
        /// <summary>The pod's usual number of cards; more are drawn smaller to fit the same width.</summary>
        private const int VanillaPodChoices = 4;

        /// <summary>Most cards the pod screen is given, so each stays readable.</summary>
        private const int MaxPodChoices = 6;

        /// <summary>The share of the screen width the pod's card row may take before it is drawn smaller.</summary>
        private const float PodRowScreenShare = 0.92f;

        private const string PodTitlePath = "Layout/Title/TitleLabel";

        // Player-facing text.
        private static LocString CarePackageRerollTooltip = "Reroll for a different care package";

        private static DupeGenerationFeature instance;

        /// <summary>Care package cards whose reroll button already has the feature's handler.</summary>
        private static readonly ConditionalWeakTable<CarePackageContainer, object> hookedCarePackages =
            new ConditionalWeakTable<CarePackageContainer, object>();

        /// <summary>The colony-start card whose GenerateCharacter is running while the start points rule applies, else null.</summary>
        private static CharacterContainer startCard;

        /// <summary>Whether <see cref="startCard"/>'s colony starts on an aquatic asteroid.</summary>
        private static bool startCardAquatic;

        /// <summary>Set once the pod's card row was scaled, so the game's own scale is only touched after that.</summary>
        private static bool scaledPodRow;

        public DupeGenerationFeature()
        {
            instance = this;
        }

        public override string Id => "DupeGeneration";

        public override string[] ConflictingMods => new[] { "DGSM2" };

        public override bool IsWanted(Options options)
        {
            return options.DupeGeneration != DupeEditingMode.Never || options.DupeGenerationPodReroll || options.DupeGenerationCarePackages
                || options.DupeGenerationPodDuplicants > 0 || options.DupeGenerationPodCarePackages > 0;
        }

        internal static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(CharacterContainer), nameof(CharacterContainer.SetInfoText)),
                nameof(CharacterContainer_Refresh_Postfix), "CharacterContainer.SetInfoText");
            Postfix(AccessTools.Method(typeof(CharacterContainer), nameof(CharacterContainer.OnCmpEnable)),
                nameof(CharacterContainer_Refresh_Postfix), "CharacterContainer.OnCmpEnable");
            Prefix(AccessTools.Method(typeof(CharacterContainer), nameof(CharacterContainer.Reshuffle), new[] { typeof(bool) }),
                nameof(CharacterContainer_Reshuffle_Prefix), "CharacterContainer.Reshuffle");
            Postfix(AccessTools.Method(typeof(CarePackageContainer), nameof(CarePackageContainer.SetInfoText)),
                nameof(CarePackageContainer_Refresh_Postfix), "CarePackageContainer.SetInfoText");
            Postfix(AccessTools.Method(typeof(CarePackageContainer), nameof(CarePackageContainer.OnCmpEnable)),
                nameof(CarePackageContainer_Refresh_Postfix), "CarePackageContainer.OnCmpEnable");
            Postfix(AccessTools.Method(typeof(CharacterContainer), nameof(CharacterContainer.GenerateCharacter), new[] { typeof(bool), typeof(string) }),
                nameof(CharacterContainer_GenerateCharacter_Postfix), "CharacterContainer.GenerateCharacter");
            Prefix(AccessTools.Method(typeof(CharacterContainer), nameof(CharacterContainer.GenerateCharacter), new[] { typeof(bool), typeof(string) }),
                nameof(CharacterContainer_GenerateCharacter_Prefix), "CharacterContainer.GenerateCharacter");
            Finalizer(AccessTools.Method(typeof(CharacterContainer), nameof(CharacterContainer.GenerateCharacter), new[] { typeof(bool), typeof(string) }),
                nameof(CharacterContainer_GenerateCharacter_Finalizer), "CharacterContainer.GenerateCharacter");
            Postfix(AccessTools.Constructor(typeof(MinionStartingStats), new[] { typeof(List<Tag>), typeof(bool), typeof(string), typeof(string), typeof(bool) }),
                nameof(MinionStartingStats_Ctor_Postfix), "MinionStartingStats(List<Tag>, bool, ...)");
            Postfix(AccessTools.Method(typeof(CarePackageContainer), nameof(CarePackageContainer.GenerateCharacter), new[] { typeof(bool) }),
                nameof(CarePackageContainer_GenerateCharacter_Postfix), "CarePackageContainer.GenerateCharacter");
            Postfix(AccessTools.Method(typeof(ImmigrantScreen), nameof(ImmigrantScreen.Initialize), new[] { typeof(Telepad) }),
                nameof(ImmigrantScreen_Initialize_Postfix), "ImmigrantScreen.Initialize");
            Prefix(AccessTools.Method(typeof(CharacterSelectionController), nameof(CharacterSelectionController.InitializeContainers)),
                nameof(InitializeContainers_Prefix), "CharacterSelectionController.InitializeContainers");
            Postfix(AccessTools.Method(typeof(CharacterSelectionController), nameof(CharacterSelectionController.InitializeContainers)),
                nameof(InitializeContainers_Postfix), "CharacterSelectionController.InitializeContainers");
        }

        protected override void OnActiveChanged()
        {
            RefreshAllCards();
        }

        public override void OnOptionsChanged()
        {
            RefreshAllCards();
        }

        /// <summary>Lets the UI show or hide its controls on the cards that exist, after an option change.</summary>
        private static void RefreshAllCards()
        {
            if (CharacterContainer.containers != null)
            {
                foreach (CharacterContainer container in CharacterContainer.containers)
                {
                    if (container != null && container.stats != null)
                    {
                        NotifyCard(container);
                    }
                }
            }
            if (CarePackageContainer.containers != null)
            {
                foreach (ITelepadDeliverableContainer item in CarePackageContainer.containers)
                {
                    if (item is CarePackageContainer package && package != null && package.info != null)
                    {
                        NotifyCarePackage(package);
                    }
                }
            }
        }

        private static void NotifyCard(CharacterContainer card)
        {
            Ui.DupeCardUi.OnCharacterCard(card, EditingAllowed(card));
        }

        private static void NotifyCarePackage(CarePackageContainer card)
        {
            Ui.DupeCardUi.OnCarePackageCard(card, CarePackagesAllowed(card));
        }

        /// <summary>The "choose care packages" option applies to this pod card.</summary>
        internal static bool CarePackagesAllowed(CarePackageContainer card)
        {
            return IsActive && Options.Instance.DupeGenerationCarePackages && card != null && card.controller != null
                && !card.controller.IsStarterMinion && card.info != null;
        }

        /// <summary>True when the option allows editing on the screen this card belongs to.</summary>
        internal static bool EditingAllowed(CharacterContainer container)
        {
            if (!IsActive || container == null || container.controller == null || container.stats == null)
            {
                return false;
            }
            DupeEditingMode mode = Options.Instance.DupeGeneration;
            return container.controller.IsStarterMinion
                ? mode != DupeEditingMode.Never
                : mode == DupeEditingMode.ColonyStartAndPod;
        }

        internal static bool PodRerollWanted => IsActive && Options.Instance.DupeGenerationPodReroll;

        private static void CharacterContainer_Refresh_Postfix(CharacterContainer __instance)
        {
            try
            {
                if (__instance.stats != null)
                {
                    NotifyCard(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.Card", e);
            }
        }

        private static void CarePackageContainer_Refresh_Postfix(CarePackageContainer __instance)
        {
            try
            {
                if (__instance.info != null)
                {
                    NotifyCarePackage(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.CarePackageCard", e);
            }
        }

        /// <summary>
        /// The card's own reroll always asks for a starting Duplicant; at the pod (where the button exists only with the
        /// pod-reroll option), ask for a pod one. Any other roll is left to the game.
        /// </summary>
        private static void CharacterContainer_Reshuffle_Prefix(CharacterContainer __instance, ref bool is_starter)
        {
            try
            {
                if (PodRerollWanted && __instance.controller != null && !__instance.controller.IsStarterMinion)
                {
                    is_starter = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.Reshuffle", e);
            }
        }

        /// <summary>
        /// A regenerated pod card gets a plain "select" click handler even when another card is already chosen;
        /// clicking it would then exceed the pod's limit, which the game reports with Debug.LogError. Put the
        /// game's own "limit reached" handler back.
        /// </summary>
        private static void CharacterContainer_GenerateCharacter_Postfix(CharacterContainer __instance)
        {
            try
            {
                CharacterSelectionController controller = __instance.controller;
                if (IsActive && LimitReached(controller) && !controller.IsSelected(__instance.stats))
                {
                    __instance.OnCharacterSelectionLimitReached();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.GenerateCharacter", e);
            }
        }

        /// <summary>The card's roll (first fill, the card's Reroll) is about to be made: the start points rule applies to it when set.</summary>
        private static void CharacterContainer_GenerateCharacter_Prefix(CharacterContainer __instance)
        {
            try
            {
                startCard = null;
                if (DupeStartPoints.AppliesTo(__instance))
                {
                    startCardAquatic = DupeGame.AquaticStart(__instance);
                    startCard = __instance;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.StartPointsCard", e);
            }
        }

        private static void CharacterContainer_GenerateCharacter_Finalizer()
        {
            startCard = null;
        }

        /// <summary>
        /// Each Duplicant the card rolls (its validity loop may roll several) is rebuilt by the start points rule before the
        /// card draws it, so the card shows the result and the start screen's own Basic Swimming finds it already there.
        /// </summary>
        private static void MinionStartingStats_Ctor_Postfix(MinionStartingStats __instance, bool is_starter_minion, string guaranteedAptitudeID)
        {
            try
            {
                if (startCard != null && is_starter_minion && IsActive)
                {
                    DupeStartPoints.Apply(__instance, startCardAquatic, guaranteedAptitudeID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.StartPoints", e);
            }
        }

        private static void CarePackageContainer_GenerateCharacter_Postfix(CarePackageContainer __instance)
        {
            try
            {
                CharacterSelectionController controller = __instance.controller;
                if (IsActive && LimitReached(controller) && !controller.IsSelected(__instance.carePackageInstanceData))
                {
                    __instance.OnCharacterSelectionLimitReached();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.CarePackageGenerate", e);
            }
        }

        /// <summary>After the session puts a new roll on a pod card (SetMinion), the same fix as after GenerateCharacter.</summary>
        internal static void RestoreLimitHandler(CharacterContainer card)
        {
            if (IsActive && card != null && LimitReached(card.controller) && !card.controller.IsSelected(card.stats))
            {
                card.OnCharacterSelectionLimitReached();
            }
        }

        private static bool LimitReached(CharacterSelectionController controller)
        {
            return controller != null && !controller.IsStarterMinion && controller.selectedDeliverables != null
                && controller.selectedDeliverables.Count >= controller.selectableCount;
        }

        /// <summary>The pod hides the cards' reroll controls each time it opens; show them again when wanted.</summary>
        private static void ImmigrantScreen_Initialize_Postfix(ImmigrantScreen __instance)
        {
            try
            {
                bool reroll = PodRerollWanted;
                // The cards' reroll row covers the window title when shown (only a letter of it peeks out
                // between two cards), so the title is hidden meanwhile; the game shows it at every opening otherwise.
                Transform title = __instance.transform.Find(PodTitlePath);
                if (title != null)
                {
                    title.gameObject.SetActive(!reroll);
                }
                if (__instance.containers == null)
                {
                    return;
                }
                if (!reroll)
                {
                    // An offer outlives an option change: hide the package reroll this feature showed (the game
                    // hides the Duplicant cards' own controls itself at every opening).
                    foreach (ITelepadDeliverableContainer item in __instance.containers)
                    {
                        if (item is CarePackageContainer package && hookedCarePackages.TryGetValue(package, out _))
                        {
                            package.SetReshufflingState(enable: false);
                        }
                    }
                    return;
                }
                foreach (ITelepadDeliverableContainer item in __instance.containers)
                {
                    if (item is CharacterContainer card)
                    {
                        card.SetReshufflingState(enable: true);
                    }
                    else if (item is CarePackageContainer package)
                    {
                        HookCarePackage(package);
                        package.SetReshufflingState(enable: true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.PodReroll", e);
            }
        }

        private static void HookCarePackage(CarePackageContainer package)
        {
            if (package.reshuffleButton == null || hookedCarePackages.TryGetValue(package, out _))
            {
                return;
            }
            hookedCarePackages.Add(package, null);
            package.reshuffleButton.onClick += () => RerollCarePackage(package);
            // The button comes from the Duplicant card and says so.
            if (package.reshuffleButton.TryGetComponent(out ToolTip tip))
            {
                // Its text comes from a string key re-read when the tip is shown.
                tip.UseFixedStringKey = false;
                tip.SetSimpleTooltip(CarePackageRerollTooltip);
            }
        }

        private static void RerollCarePackage(CarePackageContainer package)
        {
            try
            {
                if (!PodRerollWanted || package == null)
                {
                    return;
                }
                // CarePackageContainer.Reshuffle tests the wrong object for "selected", which would leave the old
                // package chosen behind a new card; deselect it first.
                if (package.controller != null && package.controller.IsSelected(package.carePackageInstanceData))
                {
                    package.DeselectDeliverable();
                }
                package.Reshuffle(is_starter: false);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.CarePackageReroll", e);
            }
        }

        /// <summary>
        /// Builds the pod's cards itself when a number of choices is set, with the game's steps in the game's
        /// order. Only when the pod creates a new offer (no containers yet); the start screen is left alone.
        /// </summary>
        private static bool InitializeContainers_Prefix(CharacterSelectionController __instance)
        {
            try
            {
                if (!IsActive || __instance.IsStarterMinion
                    || (__instance.containers != null && __instance.containers.Count > 0))
                {
                    return true;
                }
                Options options = Options.Instance;
                int duplicants = options.DupeGenerationPodDuplicants;
                int packages = options.DupeGenerationPodCarePackages;
                if (duplicants <= 0 && packages <= 0)
                {
                    return true;
                }
                bool packagesEnabled = CustomGameSettings.Instance.GetCurrentQualitySetting(CustomGameSettingConfigs.CarePackages).id == "Enabled";
                if (!packagesEnabled)
                {
                    packages = 0;
                }
                else if (packages <= 0)
                {
                    // The game's own odds (CharacterSelectionController.InitializeContainers).
                    packages = UnityEngine.Random.Range(0, 101) <= 70 ? 1 : 2;
                }
                if (duplicants <= 0)
                {
                    duplicants = packagesEnabled ? Math.Max(1, VanillaPodChoices - packages) : 3;
                }
                duplicants = Math.Min(duplicants, MaxPodChoices);
                packages = Math.Max(0, Math.Min(packages, MaxPodChoices - duplicants));

                __instance.DisableProceedButton();
                __instance.OnReplacedEvent = null;
                __instance.containers = new List<ITelepadDeliverableContainer>();
                __instance.numberOfDuplicantOptions = duplicants;
                __instance.numberOfCarePackageOptions = packages;
                for (int i = 0; i < duplicants; i++)
                {
                    CharacterContainer card = Util.KInstantiateUI<CharacterContainer>(__instance.containerPrefab.gameObject, __instance.containerParent);
                    card.SetController(__instance);
                    card.SetReshufflingState(enable: true);
                    __instance.containers.Add(card);
                }
                for (int i = 0; i < packages; i++)
                {
                    CarePackageContainer package = Util.KInstantiateUI<CarePackageContainer>(__instance.carePackageContainerPrefab.gameObject, __instance.containerParent);
                    package.SetController(__instance);
                    __instance.containers.Add(package);
                    package.gameObject.transform.SetSiblingIndex(UnityEngine.Random.Range(0, package.transform.parent.childCount));
                }
                __instance.selectedDeliverables = new List<ITelepadDeliverable>();
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.PodChoices", e);
                return true;
            }
        }

        /// <summary>
        /// Draws more than the usual four pod cards smaller only when the row would not fit the screen; the
        /// pod window grows with its row, and at common resolutions six cards fit at full size.
        /// </summary>
        private static void InitializeContainers_Postfix(CharacterSelectionController __instance)
        {
            try
            {
                if (__instance.IsStarterMinion || __instance.containerParent == null || __instance.containers == null)
                {
                    return;
                }
                int count = __instance.containers.Count;
                // Only this feature makes more than four cards, and an offer outlives an option change.
                float scale = count > VanillaPodChoices ? FitScale(__instance, count) : 1f;
                if (scale < 0.999f)
                {
                    __instance.containerParent.transform.localScale = new Vector3(scale, scale, 1f);
                    scaledPodRow = true;
                }
                else if (scaledPodRow)
                {
                    __instance.containerParent.transform.localScale = Vector3.one;
                    scaledPodRow = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.PodScale", e);
            }
        }

        /// <summary>The scale (at most 1) at which a row of this many cards fits the screen width, with a margin.</summary>
        private static float FitScale(CharacterSelectionController controller, int count)
        {
            var parent = controller.containerParent.transform as RectTransform;
            var card = controller.containerPrefab != null ? controller.containerPrefab.transform as RectTransform : null;
            // The pod screen is still inactive when its cards are made.
            Canvas canvas = controller.containerParent.GetComponentInParent<Canvas>(true);
            if (parent == null || card == null || canvas == null)
            {
                return (float)VanillaPodChoices / count;
            }
            float width = count * card.rect.width;
            if (parent.TryGetComponent(out HorizontalLayoutGroup row))
            {
                width += (count - 1) * row.spacing + row.padding.horizontal;
            }
            float needed = width * canvas.rootCanvas.scaleFactor;
            float available = Screen.width * PodRowScreenShare;
            return needed <= available ? 1f : available / needed;
        }
    }
}
