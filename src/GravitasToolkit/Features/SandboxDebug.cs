using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A DEBUG button beside the game's SANDBOX button (top left), shown while the colony has sandbox unlocked. It
    /// switches the game's own debug mode (DebugHandler.enabled: the developer keys and the Ctrl+` tools) on and off
    /// live. The button is a copy of the sandbox toggle, sized to its label, so it looks like the game's own.
    ///
    /// Debug mode starts off in every colony and is turned off again when the colony is left or sandbox is locked, with
    /// instant build, which would otherwise carry into the next colony and withhold its achievements. When the game
    /// itself runs in debug mode (debug_enable.txt, the main-menu cheat code) the button is not shown and the game's
    /// mode is left alone. The game's crash and dump keys stay inert: they also need GenericGameSettings.developerDebugEnable.
    /// Nothing is saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Sandbox, "sprite:hud_immunity|sprite:icon_category_misc",
        Summary = "A Debug button beside Sandbox turns the game's debug keys on and off.")]
    internal sealed class SandboxDebug : Feature
    {
        private static LocString Label = "DEBUG";
        private static LocString TooltipOff = "Debug mode is off. Click to turn on the game's developer keys.";
        private static LocString TooltipOn = "Debug mode is on. Click to turn it off.";
        private static LocString KeyInstantBuild = "{0} Instant build";
        private static LocString KeyTeleport = "{0} Move the selection to the cursor";
        private static LocString KeyDiscover = "{0} Discover all elements";
        private static LocString KeySuperSpeed = "{0} Super speed";
        private static LocString KeyDevTools = "{0} Developer tools";

        private const string ButtonName = "GravitasToolkitDebugButton";
        private const string IconSprite = "hud_immunity";
        private const int StateOff = 1;
        private const int StateOn = 2;

        private static SandboxDebug instance;

        /// <summary>True while debug mode is on because of our button (not the game's own setting).</summary>
        private static bool ours;

        private MultiToggle button;

        public SandboxDebug()
        {
            instance = this;
        }

        public override string Id => "SandboxDebug";

        public override bool IsWanted(Options options) => options.SandboxDebug;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(TopLeftControlScreen), nameof(TopLeftControlScreen.OnActivate)),
                nameof(TopLeftControlScreen_OnActivate_Postfix), "TopLeftControlScreen.OnActivate");
            Postfix(AccessTools.Method(typeof(TopLeftControlScreen), nameof(TopLeftControlScreen.UpdateSandboxToggleState)),
                nameof(UpdateSandboxToggleState_Postfix), "TopLeftControlScreen.UpdateSandboxToggleState");
            ForgetOnSceneLoad(() =>
            {
                SetDebug(false, leavingColony: true);
                button = null;
            });
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                SetDebug(false);
            }
            Refresh();
        }

        private static bool SandboxUnlocked => SaveGame.Instance != null && SaveGame.Instance.sandboxEnabled;

        /// <summary>Debug mode set by the game itself; then the button stays hidden and the mode untouched.</summary>
        private static bool GameOwnsDebug => DebugHandler.enabled && !ours;

        private void Refresh()
        {
            TopLeftControlScreen screen = TopLeftControlScreen.Instance;
            if (screen == null)
            {
                return;
            }
            if (ours && !SandboxUnlocked)
            {
                SetDebug(false);
            }
            bool show = Active && SandboxUnlocked && !GameOwnsDebug;
            if (show && button == null)
            {
                button = CreateButton(screen);
            }
            if (button == null)
            {
                return;
            }
            button.gameObject.SetActive(show);
            if (show)
            {
                button.ChangeState(ours ? StateOn : StateOff);
                ToolTip tip = button.GetComponent<ToolTip>();
                if (tip != null)
                {
                    tip.SetSimpleTooltip(TooltipText());
                }
            }
        }

        private static string TooltipText()
        {
            if (!ours)
            {
                return TooltipOff;
            }
            return string.Join("\n",
                TooltipOn.ToString(),
                "",
                string.Format(KeyInstantBuild, GameUtil.GetHotkeyString(global::Action.DebugInstantBuildMode)),
                string.Format(KeyTeleport, GameUtil.GetHotkeyString(global::Action.DebugTeleport)),
                string.Format(KeyDiscover, GameUtil.GetHotkeyString(global::Action.DebugDiscoverAllElements)),
                string.Format(KeySuperSpeed, GameUtil.GetHotkeyString(global::Action.DebugSuperSpeed)),
                // The developer tools key is fixed in DevToolManager, not a binding.
                string.Format(KeyDevTools, STRINGS.UI.FormatAsHotkey("[CTRL + `]")));
        }

        /// <summary>A copy of the game's sandbox toggle, relabelled, placed right after it and narrowed to its label.</summary>
        private static MultiToggle CreateButton(TopLeftControlScreen screen)
        {
            MultiToggle source = screen.sandboxToggle;
            if (source == null)
            {
                return null;
            }
            GameObject go = Util.KInstantiateUI(source.gameObject, source.transform.parent.gameObject);
            go.name = ButtonName;
            go.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);
            MultiToggle toggle = go.GetComponent<MultiToggle>();
            toggle.onClick = OnClick;
            Sprite icon = Assets.GetSprite(IconSprite);
            Transform fg = go.transform.Find("FG");
            if (icon != null && fg != null && fg.TryGetComponent(out Image image))
            {
                image.sprite = icon;
            }
            LocText sourceText = source.GetComponentInChildren<LocText>(true);
            LocText text = go.GetComponentInChildren<LocText>(true);
            if (text != null && sourceText != null)
            {
                text.key = "";
                text.SetText(Label);
                text.ForceMeshUpdate();
                // Same space after the label as the sandbox button has after its own.
                float width = source.rectTransform().rect.width - (sourceText.preferredWidth - text.preferredWidth);
                LayoutElement layout = go.AddOrGet<LayoutElement>();
                layout.minWidth = width;
                layout.preferredWidth = width;
                layout.flexibleWidth = 0f;
                go.rectTransform().SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }
            return toggle;
        }

        private static void OnClick()
        {
            try
            {
                if (!instance.Active || !SandboxUnlocked || GameOwnsDebug)
                {
                    return;
                }
                SetDebug(!ours);
                KMonoBehaviour.PlaySound(GlobalAssets.GetSound(ours ? "SandboxTool_Toggle_On" : "SandboxTool_Toggle_Off"));
                instance.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxDebug.Click", e);
            }
        }

        /// <summary>
        /// Turns debug mode on or off; off also ends instant build. Does nothing to a debug mode the game set. While the
        /// colony is being left, its screens are going away, so instant build ends without the game's menu refresh.
        /// </summary>
        private static void SetDebug(bool on, bool leavingColony = false)
        {
            if (on == ours || (on && DebugHandler.enabled))
            {
                return;
            }
            if (!on && DebugHandler.InstantBuildMode)
            {
                if (leavingColony || Game.Instance == null)
                {
                    DebugHandler.InstantBuildMode = false;
                    // The game's toggle also pushes or pops this input config; keep that list in step.
                    InterfaceTool.ToggleConfig(global::Action.DebugInstantBuildMode);
                }
                else
                {
                    DebugHandler.ToggleInstantBuildMode();
                }
            }
            DebugHandler.SetDebugEnabled(on);
            ours = on;
            if (!leavingColony && PlanScreen.Instance != null)
            {
                // Debug mode decides which debug buildings the build menu offers.
                PlanScreen.Instance.Refresh();
            }
            if (BuildWatermark.Instance != null)
            {
                BuildWatermark.Instance.RefreshText();
            }
        }

        private static void TopLeftControlScreen_OnActivate_Postfix()
        {
            try
            {
                // With sandbox unlocked at load, OnActivate's own refresh has already made the button.
                instance.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxDebug.TopLeftControlScreen.OnActivate", e);
            }
        }

        private static void UpdateSandboxToggleState_Postfix()
        {
            try
            {
                instance.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxDebug.UpdateSandboxToggleState", e);
            }
        }
    }
}
