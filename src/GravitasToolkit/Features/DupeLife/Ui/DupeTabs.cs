using System;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// Adds the Life tab to the details panel, after the game's own four. The game shows a tab only while its panel is
    /// valid for the selection, so it appears for Duplicants alone.
    /// </summary>
    internal static class DupeTabs
    {
        public const string LifeId = "DUPELIFE_LIFE";

        private const float MinLabelSize = 9f;

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(DetailTabHeader), nameof(DetailTabHeader.Init)), "DetailTabHeader.Init",
                typeof(DupeTabs), postfix: nameof(Init_Postfix));
        }

        private static void Init_Postfix(DetailTabHeader __instance)
        {
            try
            {
                // The template lives under an inactive holder, so the cloned vanilla panel never wakes up.
                GameObject holder = new GameObject("DupeLifeTabTemplates");
                holder.SetActive(false);
                holder.transform.SetParent(__instance.transform, false);
                Sprite icon = Assets.GetSprite("icon_category_morale") ?? Assets.GetSprite("icon_display_screen_bio");
                __instance.MakeTab(LifeId, LifeText.TabLife, icon, LifeText.TabLifeTooltip, Template<LifePanel>(__instance.minionPersonalityPanel, holder));
                // Four tabs share the header's width evenly, which cuts "Properties": a label too long for its tab shrinks
                // instead.
                foreach (MultiToggle tab in __instance.tabs.Values)
                {
                    LocText label = tab.GetComponent<HierarchyReferences>().GetReference<LocText>("label");
                    label.fontSizeMax = label.fontSize;
                    label.fontSizeMin = MinLabelSize;
                    label.enableAutoSizing = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeTabs.Init", e);
            }
        }

        /// <summary>
        /// A copy of the Bio tab's panel with its own component swapped for <typeparamref name="T"/>, so the new panel
        /// keeps the vanilla layout (size, padding, spacing) and its sections stack the same way.
        /// </summary>
        private static GameObject Template<T>(GameObject vanilla, GameObject holder) where T : DupeTab
        {
            GameObject template = UnityEngine.Object.Instantiate(vanilla, holder.transform, false);
            template.name = typeof(T).Name;
            UnityEngine.Object.DestroyImmediate(template.GetComponent<MinionPersonalityPanel>());
            for (int i = template.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(template.transform.GetChild(i).gameObject);
            }
            template.AddComponent<T>();
            return template;
        }
    }
}
