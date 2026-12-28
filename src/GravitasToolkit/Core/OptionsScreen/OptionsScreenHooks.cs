using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Opens <see cref="OptionsScreen"/> where the game would show PLib's dialog (the Mods screen's Options button). If the
    /// screen cannot be built, PLib's dialog opens.
    /// </summary>
    internal static class OptionsScreenHooks
    {
        /// <summary>Property of PLib's OpenDialogArgs, read by name as PLib itself does (the args may come from another copy).</summary>
        private const string OptionsTypeProperty = "OptionsType";

        internal static void Install(Harmony harmony)
        {
            // POptions.Process(0, args) is how the Options button (made by whichever PLib copy runs the registry) reaches
            // this mod's own POptions, which then builds PLib's OptionsDialog. A prefix here replaces only that step.
            Patching.TryPatch(harmony, AccessTools.Method(typeof(POptions), nameof(POptions.Process)), "POptions.Process",
                typeof(OptionsScreenHooks), "options screen", prefix: nameof(Process_Prefix));
            ModsScreenDot.Install(harmony);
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
    }
}
