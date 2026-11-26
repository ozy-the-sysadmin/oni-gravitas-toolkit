using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Opens <see cref="OptionsScreen"/> where the game would show PLib's dialog (the Mods screen's Options button),
    /// and from a "GravitasToolkit options" button in the pause menu. If the screen cannot be built, PLib's dialog opens.
    /// </summary>
    internal static class OptionsScreenHooks
    {
        /// <summary>Property of PLib's OpenDialogArgs, read by name as PLib itself does (the args may come from another copy).</summary>
        private const string OptionsTypeProperty = "OptionsType";

        internal static void Install(Harmony harmony)
        {
            // POptions.Process(0, args) is how the Options button (made by whichever PLib copy runs the registry) reaches
            // this mod's own POptions, which then builds PLib's OptionsDialog. A prefix here replaces only that step.
            Patch(harmony, AccessTools.Method(typeof(POptions), nameof(POptions.Process)), nameof(Process_Prefix), prefix: true);
            Patch(harmony, AccessTools.Method(typeof(PauseScreen), nameof(PauseScreen.ConfigureButtonInfos)), nameof(ConfigureButtonInfos_Postfix), prefix: false);
        }

        private static void Patch(Harmony harmony, MethodBase target, string patch, bool prefix)
        {
            if (target == null)
            {
                Log.Warn("options screen: patch target for " + patch + " not found");
                return;
            }
            try
            {
                HarmonyMethod method = new HarmonyMethod(typeof(OptionsScreenHooks), patch);
                harmony.Patch(target, prefix: prefix ? method : null, postfix: prefix ? null : method);
            }
            catch (Exception e)
            {
                Log.Warn("options screen: patching " + target.Name + " failed: " + e);
            }
        }

        /// <summary>Opens the screen, or PLib's dialog when it cannot be built.</summary>
        internal static void Open()
        {
            if (OptionsScreen.Show())
            {
                return;
            }
            try
            {
                new OptionsDialog(typeof(Options)).ShowDialog();
            }
            catch (Exception e)
            {
                Log.Warn("options dialog could not be shown: " + e);
            }
        }

        private static bool Process_Prefix(uint operation, object args)
        {
            try
            {
                if (operation == 0 && PPatchTools.TryGetPropertyValue(args, OptionsTypeProperty, out Type type) && type == typeof(Options))
                {
                    // False skips PLib's dialog; true (screen not built) lets it open as before.
                    return !OptionsScreen.Show();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("OptionsScreenHooks.Process", e);
            }
            return true;
        }

        /// <summary>The pause menu rebuilds its button list on every show; the GravitasToolkit button goes after Options.</summary>
        private static void ConfigureButtonInfos_Postfix(PauseScreen __instance)
        {
            try
            {
                IList<KButtonMenu.ButtonInfo> buttons = __instance.buttons;
                if (buttons == null)
                {
                    return;
                }
                string options = STRINGS.UI.FRONTEND.PAUSE_SCREEN.OPTIONS;
                int insertAt = buttons.Count;
                for (int i = 0; i < buttons.Count; i++)
                {
                    if (buttons[i] != null && buttons[i].text == options)
                    {
                        insertAt = i + 1;
                        break;
                    }
                }
                List<KButtonMenu.ButtonInfo> list = new List<KButtonMenu.ButtonInfo>(buttons);
                list.Insert(insertAt, new KButtonMenu.ButtonInfo(OptionsText.PauseMenuButton, global::Action.NumActions, Open));
                __instance.buttons = list.ToArray();
            }
            catch (Exception e)
            {
                Log.WarnOnce("OptionsScreenHooks.PauseMenu", e);
            }
        }
    }
}
