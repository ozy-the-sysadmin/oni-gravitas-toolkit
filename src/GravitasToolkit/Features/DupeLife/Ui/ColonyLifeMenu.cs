using System;
using System.Collections.Generic;
using HarmonyLib;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// Adds "Colony life" to the top-right management menu, after Research, opening <see cref="ColonyLifeScreen"/>
    /// like the game's own screens (one open at a time, Escape or a second click closes it). The menu builds its buttons
    /// once per colony in <c>KIconToggleMenu.Setup</c>, called from <c>ManagementMenu.OnPrefabInit</c> after the
    /// screens are registered, so the entry is added to the list and the registry just before.
    /// </summary>
    internal static class ColonyLifeMenu
    {
        private const string Icon = "icon_category_morale";

        /// <summary>The menu entry of the loaded colony (its button is made by the menu's Setup).</summary>
        private static ManagementMenu.ManagementMenuToggleInfo entry;

        /// <summary>This entry of the management menu is Colony life.</summary>
        public static bool Is(KIconToggleMenu.ToggleInfo info) => info != null && info == entry;

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(KIconToggleMenu), nameof(KIconToggleMenu.Setup), new[] { typeof(List<KIconToggleMenu.ToggleInfo>) }),
                "KIconToggleMenu.Setup", typeof(ColonyLifeMenu), prefix: nameof(Setup_Prefix));
        }

        private static void Setup_Prefix(KIconToggleMenu __instance, List<KIconToggleMenu.ToggleInfo> toggleInfo)
        {
            try
            {
                if (!(__instance is ManagementMenu menu) || toggleInfo == null || menu.vitalsScreen == null)
                {
                    return;
                }
                ColonyLifeScreen screen = ColonyLifeScreen.Create(menu.GetComponentInParent<UnityEngine.Canvas>().rootCanvas.transform);
                ManagementMenu.ManagementMenuToggleInfo info = new ManagementMenu.ManagementMenuToggleInfo(LifeText.ColonyLife, Icon, null,
                    Action.NumActions, LifeText.ColonyLifeTooltip);
                entry = info;
                menu.ScreenInfoMatch.Add(info, new ManagementMenu.ScreenData { screen = screen, toggleInfo = info, tabIdx = 8 });
                int at = toggleInfo.IndexOf(menu.reportsInfo);
                toggleInfo.Insert(at < 0 ? toggleInfo.Count : at, info);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ColonyLifeMenu.Setup", e);
            }
        }

        /// <summary>Opens the screen through the menu (as a click on its button would).</summary>
        public static bool Open()
        {
            ManagementMenu menu = ManagementMenu.Instance;
            if (menu == null || ColonyLifeScreen.Instance == null || !LifeOptions.ColonyLife)
            {
                return false;
            }
            foreach (KeyValuePair<ManagementMenu.ManagementMenuToggleInfo, ManagementMenu.ScreenData> kv in menu.ScreenInfoMatch)
            {
                if (kv.Value.screen == ColonyLifeScreen.Instance)
                {
                    return menu.OpenScreen(kv.Value);
                }
            }
            return false;
        }

        /// <summary>Shows the menu button while the part is on; turned off, the button goes and the screen closes.</summary>
        internal static void ShowButton()
        {
            try
            {
                bool on = LifeOptions.ColonyLife;
                if (entry?.toggle != null)
                {
                    entry.toggle.gameObject.SetActive(on);
                }
                if (!on && ColonyLifeScreen.Instance != null && ColonyLifeScreen.Instance.gameObject.activeInHierarchy)
                {
                    ManagementMenu.Instance?.CloseAll();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ColonyLifeMenu.ShowButton", e);
            }
        }
    }
}
