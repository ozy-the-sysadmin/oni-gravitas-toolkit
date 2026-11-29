using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Makes the "unlock sandbox" choice in the game options reversible.
    ///
    /// In the base game the button greys out once sandbox is unlocked for a colony
    /// (GameOptionsScreen.SetSandboxModeActive) and the flag SaveGame.sandboxEnabled stays set for
    /// good. With this feature the button stays usable: pressing it on an unlocked colony locks
    /// sandbox again. Because sandboxEnabled is also what the game reads to withhold achievements,
    /// locking again makes the colony eligible for them once more; that is intended.
    /// </summary>
    [FeatureInfo(FeatureCategory.Sandbox, "sprite:lock|sprite:icon_category_misc", IdeaBy = "蓝翡翠", IdeaMod = "Remove Sandbox Lock Mode")]
    internal sealed class SandboxUnlock : Feature
    {
        private static SandboxUnlock instance;

        public SandboxUnlock()
        {
            instance = this;
        }

        public override string Id => "SandboxUnlock";

        public override string[] ConflictingMods => new[] { "RemoveSandboxLockMode" };

        public override bool IsWanted(Options options) => options.SandboxUnlock;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(GameOptionsScreen), nameof(GameOptionsScreen.SetSandboxModeActive)),
                nameof(SetSandboxModeActive_Postfix), "GameOptionsScreen.SetSandboxModeActive");
            Prefix(AccessTools.Method(typeof(GameOptionsScreen), nameof(GameOptionsScreen.OnUnlockSandboxMode)),
                nameof(OnUnlockSandboxMode_Prefix), "GameOptionsScreen.OnUnlockSandboxMode");
        }

        // The original has just greyed the button out for an unlocked colony; make it usable again.
        // The checkmark it also sets keeps showing that sandbox is unlocked.
        private static void SetSandboxModeActive_Postfix(GameOptionsScreen __instance, bool active)
        {
            try
            {
                if (!instance.Active || !active || __instance.sandboxButton == null)
                {
                    return;
                }
                __instance.sandboxButton.isInteractable = true;
                CanvasGroup group = __instance.sandboxButton.gameObject.GetComponentInParent<CanvasGroup>();
                if (group != null)
                {
                    group.alpha = 1f;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxUnlock.SetSandboxModeActive", e);
            }
        }

        // The button's click handler. On a locked colony the original runs (warning dialog, optional
        // backup save). On an unlocked colony, lock sandbox again instead.
        private static bool OnUnlockSandboxMode_Prefix(GameOptionsScreen __instance)
        {
            try
            {
                if (!instance.Active || SaveGame.Instance == null || !SaveGame.Instance.sandboxEnabled)
                {
                    return true;
                }
                if (Game.Instance != null && Game.Instance.SandboxModeActive)
                {
                    // Same call the top-left sandbox toggle makes: hides the sandbox tools and refreshes the menus.
                    Game.Instance.SandboxModeActive = false;
                }
                SaveGame.Instance.sandboxEnabled = false;
                __instance.SetSandboxModeActive(false);
                if (TopLeftControlScreen.Instance != null)
                {
                    TopLeftControlScreen.Instance.UpdateSandboxToggleState();
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxUnlock.OnUnlockSandboxMode", e);
                return true;
            }
        }
    }
}
