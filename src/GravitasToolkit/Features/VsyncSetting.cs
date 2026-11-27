using System;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.PerfMonitor;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A Vertical Sync toggle in the game's Graphics options, on its own row under Low Resolution Textures: a copy of that
    /// row made each time the screen opens, so its look, sound and scale are the game's. A click sets QualitySettings.vSyncCount
    /// at once (no Apply, like the UI scale slider) and remembers the choice in the options file
    /// (<see cref="Options.VsyncSettingOn"/>), which holds nothing until the first click.
    /// A remembered choice is applied when the mod loads (the game applies its own graphics settings just before) and again
    /// after the screen's Apply changes the quality level, since a quality level brings its own vSyncCount.
    /// Turned off: the toggle goes and the game's own value comes back if this feature replaced it.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_display_screen_status|sprite:icon_clock", Summary = "Adds a Vertical Sync toggle to the game's Graphics options.")]
    internal sealed class VsyncSetting : Feature
    {
        public static LocString Label = "Vertical Sync";
        public static LocString Tooltip = "Caps the frame rate at the screen's refresh rate to prevent tearing.";
        public static LocString MoonoHolds = "Moono's own setting decides for now: vertical sync is {0}.";

        private static VsyncSetting instance;

        private static GraphicsOptionsScreen openScreen;
        private static GameObject row;
        private static MultiToggle toggle;

        /// <summary>The game's vSyncCount from before this feature last replaced it; -1 while it has not.</summary>
        private static int gameVsync = -1;

        private static int levelBeforeApply;

        public VsyncSetting()
        {
            instance = this;
        }

        public override string Id => "VsyncSetting";

        public override bool IsWanted(Options options) => options.VsyncSetting;

        /// <summary>True while the toggle is offered in the Graphics options.</summary>
        public static bool Offered => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(GraphicsOptionsScreen), nameof(GraphicsOptionsScreen.OnSpawn)),
                nameof(Screen_OnSpawn_Postfix), "GraphicsOptionsScreen.OnSpawn");
            Prefix(AccessTools.Method(typeof(GraphicsOptionsScreen), nameof(GraphicsOptionsScreen.ApplySettings)),
                nameof(Screen_ApplySettings_Prefix), "GraphicsOptionsScreen.ApplySettings");
            Postfix(AccessTools.Method(typeof(GraphicsOptionsScreen), nameof(GraphicsOptionsScreen.ApplySettings)),
                nameof(Screen_ApplySettings_Postfix), "GraphicsOptionsScreen.ApplySettings");
            if (Active)
            {
                ApplyChoice();
            }
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                ApplyChoice();
                if (openScreen != null)
                {
                    AddToggle(openScreen);
                }
                return;
            }
            if (row != null)
            {
                UnityEngine.Object.Destroy(row);
                row = null;
                toggle = null;
            }
            if (gameVsync >= 0)
            {
                QualitySettings.vSyncCount = gameVsync;
                gameVsync = -1;
            }
        }

        /// <summary>Sets the remembered choice, if there is one; keeps the game's value to put back when turned off.</summary>
        private static void ApplyChoice()
        {
            bool? on = Options.Instance.VsyncSettingOn;
            if (!on.HasValue)
            {
                return;
            }
            int want = on.Value ? 1 : 0;
            if (gameVsync < 0)
            {
                gameVsync = QualitySettings.vSyncCount;
            }
            if (QualitySettings.vSyncCount != want)
            {
                QualitySettings.vSyncCount = want;
                Log.Info("vertical sync " + (on.Value ? "on" : "off") + " as set in the Graphics options");
            }
        }

        private static void Screen_OnSpawn_Postfix(GraphicsOptionsScreen __instance)
        {
            try
            {
                openScreen = __instance;
                if (instance.Active)
                {
                    AddToggle(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("VsyncSetting.OnSpawn", e);
            }
        }

        private static void Screen_ApplySettings_Prefix()
        {
            try
            {
                if (instance.Active)
                {
                    levelBeforeApply = QualitySettings.GetQualityLevel();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("VsyncSetting.ApplySettingsBefore", e);
            }
        }

        private static void Screen_ApplySettings_Postfix()
        {
            try
            {
                if (!instance.Active || !Options.Instance.VsyncSettingOn.HasValue || QualitySettings.GetQualityLevel() == levelBeforeApply)
                {
                    return;
                }
                gameVsync = QualitySettings.vSyncCount;
                ApplyChoice();
            }
            catch (Exception e)
            {
                Log.WarnOnce("VsyncSetting.ApplySettings", e);
            }
        }

        /// <summary>
        /// A copy of the screen's Low Resolution Textures row (row, then the group holding the toggle, then the toggle),
        /// placed right after it in the Display section's vertical layout.
        /// </summary>
        private static void AddToggle(GraphicsOptionsScreen screen)
        {
            MultiToggle lowRes = screen.lowResToggle;
            Transform lowResRow = lowRes == null || lowRes.transform.parent == null ? null : lowRes.transform.parent.parent;
            if (lowResRow == null || lowResRow.parent == null || (row != null && row.transform.parent == lowResRow.parent))
            {
                return;
            }
            row = Util.KInstantiateUI(lowResRow.gameObject, lowResRow.parent.gameObject, true);
            row.name = "VsyncRow";
            row.transform.SetSiblingIndex(lowResRow.GetSiblingIndex() + 1);
            toggle = row.GetComponentInChildren<MultiToggle>();
            toggle.name = "VsyncToggle";
            foreach (ToolTip copied in row.GetComponentsInChildren<ToolTip>(true))
            {
                UnityEngine.Object.DestroyImmediate(copied);
            }
            LocText label = toggle.GetComponentInChildren<LocText>();
            if (label != null)
            {
                label.key = "";
                label.SetText(Label);
            }
            toggle.ChangeState(IsOn() ? 1 : 0);
            toggle.onClick += OnToggleClick;
            UiKit.Tip(toggle.gameObject, TooltipText());
        }

        private static bool IsOn()
        {
            bool? on = Options.Instance.VsyncSettingOn;
            return on ?? QualitySettings.vSyncCount > 0;
        }

        private static string TooltipText()
        {
            int moono = PerfEnvironment.MoonoVsyncOverride();
            if (moono < 0)
            {
                return Tooltip;
            }
            return Tooltip + "\n" + string.Format(MoonoHolds, moono > 0 ? (string)PerfText.VsyncOnWord : (string)PerfText.VsyncOffWord);
        }

        private static void OnToggleClick()
        {
            try
            {
                if (!instance.Active || toggle == null)
                {
                    return;
                }
                bool on = toggle.CurrentState == 0;
                toggle.ChangeState(on ? 1 : 0);
                Options.Instance.VsyncSettingOn = on;
                ApplyChoice();
                POptions.WriteSettings(Options.Instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("VsyncSetting.Click", e);
            }
        }
    }
}
