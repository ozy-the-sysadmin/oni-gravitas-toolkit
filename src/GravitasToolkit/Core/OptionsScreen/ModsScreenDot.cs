using System;
using HarmonyLib;
using PeterHan.PLib.Options;
using PeterHan.PLib.UI;
using UnityEngine;
using T = GravitasToolkit.Core.OptionsText;

namespace GravitasToolkit.Core
{
    /// <summary>A dot on this mod's Options button in the Mods screen while the options window has news unread, with how much
    /// in the button's tooltip.</summary>
    internal static class ModsScreenDot
    {
        /// <summary>The name PLib gives the button, in whichever mod's copy made it.</summary>
        private const string ButtonName = "ModSettingsButton";

        private static readonly Color Colour = new Color32(111, 211, 224, 255);

        private static GameObject button;
        private static GameObject dot;
        private static string plainTooltip;

        internal static void Install(Harmony harmony)
        {
            Patching.TryPatch(harmony, AccessTools.Method(typeof(ModsScreen), nameof(ModsScreen.BuildDisplay)), "ModsScreen.BuildDisplay",
                typeof(ModsScreenDot), "news on the Options button", postfix: nameof(BuildDisplay_Postfix));
        }

        /// <summary>After PLib's own postfix, which adds the button.</summary>
        [HarmonyPriority(Priority.Last)]
        private static void BuildDisplay_Postfix(ModsScreen __instance)
        {
            try
            {
                button = null;
                // By id: the screen's list may hold another copy of the entry than the one loaded.
                string own = POptions.GetModFromType(typeof(Options))?.staticID;
                foreach (ModsScreen.DisplayedMod shown in __instance.displayedMods)
                {
                    if (own == null || Global.Instance.modManager.mods[shown.mod_index].staticID != own)
                    {
                        continue;
                    }
                    Transform found = shown.rect_transform.Find(ButtonName);
                    if (found != null)
                    {
                        button = found.gameObject;
                        plainTooltip = button.TryGetComponent(out ToolTip tip) && tip.multiStringCount > 0 ? tip.GetMultiString(0) : null;
                    }
                }
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModsScreenDot.BuildDisplay", e);
            }
        }

        /// <summary>Shows or takes away the dot; also when the options window closes over the Mods screen.</summary>
        internal static void Refresh()
        {
            if (button == null)
            {
                return;
            }
            if (dot != null)
            {
                UnityEngine.Object.Destroy(dot);
            }
            OptionsNews news = OptionsNews.MayHaveNews(Options.Instance) ? new OptionsNews(OptionsModel.Load()) : null;
            bool any = news != null && news.Any;
            if (any)
            {
                dot = OptionsIcons.AddDot(button, new Vector2(1f, 1f), new Vector2(3f, 3f), 10f, Colour);
            }
            PUIElements.SetToolTip(button, any && news.Count > 0 ? string.Format(T.ModsButtonFormat, news.Count, news.Since) : plainTooltip);
        }
    }
}
