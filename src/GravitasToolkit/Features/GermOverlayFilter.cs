using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A click on a germ type in the germ overlay's legend hides that type in the overlay, on cells, buildings, items,
    /// storages, pipe contents and germ-source markers; another click shows it again. Hidden rows get a hollow swatch and
    /// a dimmed name. The choice lasts until the colony is left, like the overlay's own pipe filter; nothing is saved.
    ///
    /// Germ types are matched by disease index, never by colour, so two types sharing a colour hide independently:
    ///  - cells: postfix on SimDebugView.GetDiseaseColour (run on worker threads; reads one array);
    ///  - objects: DiseaseContainers.UpdateOverlayColours picks the winning germ of an object, its stored items and its
    ///    pipe contents; a transpiler passes each of the three readings through a filter that turns a hidden type into
    ///    "no germ", so the next visible type wins as it would without the hidden one;
    ///  - markers: postfix on DiseaseSourceVisualizer.Show.
    /// The legend rows are pooled objects shared by every overlay; a <see cref="GermLegendRow"/> is put on the germ rows
    /// when the germ legend is built and does nothing on rows another overlay uses.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:overlay_disease|building:LogicDiseaseSensor")]
    internal sealed class GermOverlayFilter : Feature
    {
        private static LocString HideHint = "Click to hide in the overlay";
        private static LocString ShowHint = "Click to show in the overlay";

        private static GermOverlayFilter instance;

        /// <summary>Hidden germ types by disease index, or null when none is hidden. Replaced, never resized, so the
        /// worker threads drawing cells always read a whole array.</summary>
        private static volatile bool[] hidden;

        public GermOverlayFilter()
        {
            instance = this;
        }

        public override string Id => "GermOverlayFilter";

        public override bool IsWanted(Options options) => options.GermOverlayFilter;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(SimDebugView), nameof(SimDebugView.GetDiseaseColour)),
                nameof(GetDiseaseColour_Postfix), "SimDebugView.GetDiseaseColour");
            Transpiler(AccessTools.Method(typeof(DiseaseContainers), nameof(DiseaseContainers.UpdateOverlayColours)),
                nameof(UpdateOverlayColours_Transpiler), "DiseaseContainers.UpdateOverlayColours");
            Postfix(AccessTools.Method(typeof(DiseaseSourceVisualizer), nameof(DiseaseSourceVisualizer.Show)),
                nameof(DiseaseSourceVisualizer_Show_Postfix), "DiseaseSourceVisualizer.Show");
            Postfix(AccessTools.Method(typeof(OverlayLegend), nameof(OverlayLegend.PopulateGeneratedLegend)),
                nameof(PopulateGeneratedLegend_Postfix), "OverlayLegend.PopulateGeneratedLegend");
            ForgetOnSceneLoad(() => hidden = null);
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                if (OverlayLegend.Instance != null && OverlayLegend.Instance.activeUnitObjs != null)
                {
                    AttachRows(OverlayLegend.Instance);
                }
                return;
            }
            bool wasHiding = hidden != null;
            hidden = null;
            RemoveRows();
            if (wasHiding)
            {
                RedrawOverlay();
            }
        }

        internal static bool IsHidden(int diseaseIdx)
        {
            bool[] now = hidden;
            return now != null && diseaseIdx >= 0 && diseaseIdx < now.Length && now[diseaseIdx];
        }

        /// <summary>Hides or shows one germ type in the overlay.</summary>
        internal static void Toggle(int diseaseIdx)
        {
            int count = Db.Get().Diseases.Count;
            if (diseaseIdx < 0 || diseaseIdx >= count)
            {
                return;
            }
            bool[] next = new bool[count];
            bool[] now = hidden;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                next[i] = now != null && i < now.Length && now[i];
                if (i == diseaseIdx)
                {
                    next[i] = !next[i];
                }
                any |= next[i];
            }
            hidden = any ? next : null;
            RedrawOverlay();
            RefreshLegend();
        }

        private static void RedrawOverlay()
        {
            if (Game.Instance != null)
            {
                Game.Instance.ForceOverlayUpdate();
            }
            HashedString mode = OverlayScreen.Instance != null ? OverlayScreen.Instance.GetMode() : OverlayModes.None.ID;
            foreach (DiseaseSourceVisualizer marker in Components.DiseaseSourceVisualizers.Items)
            {
                if (marker != null)
                {
                    marker.Show(mode);
                }
            }
        }

        // ---- Drawing ----------------------------------------------------------------------------

        private static void GetDiseaseColour_Postfix(int cell, ref Color __result)
        {
            try
            {
                if (hidden != null && IsHidden(Grid.DiseaseIdx[cell]))
                {
                    __result.a = 0f;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermOverlayFilter.Cell", e);
            }
        }

        private static IEnumerable<CodeInstruction> UpdateOverlayColours_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo visual = AccessTools.Method(typeof(DiseaseContainers), nameof(DiseaseContainers.GetVisualDiseaseIdxAndCount));
            MethodInfo contents = AccessTools.Method(typeof(ConduitFlow), nameof(ConduitFlow.GetContents), new[] { typeof(int) });
            int visuals = 0, headers = 0, pipes = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(visual))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(GermOverlayFilter), nameof(VisualDisease));
                    visuals++;
                    yield return instruction;
                    continue;
                }
                yield return instruction;
                if (instruction.operand is MethodInfo called && called.Name == "GetHeader" && called.ReturnType == typeof(DiseaseHeader))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GermOverlayFilter), nameof(VisibleHeader)));
                    headers++;
                }
                else if (instruction.Calls(contents))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GermOverlayFilter), nameof(VisibleContents)));
                    pipes++;
                }
            }
            if (visuals != 1 || headers != 1 || pipes != 1)
            {
                throw new InvalidOperationException("UpdateOverlayColours changed shape: " + visuals + " visual, " + headers + " storage, " + pipes + " pipe readings");
            }
        }

        /// <summary>The object's own germs, or none when their type is hidden.</summary>
        private static void VisualDisease(DiseaseContainers containers, DiseaseHeader header, ref DiseaseContainer payload, out int diseaseIdx, out int diseaseCount)
        {
            containers.GetVisualDiseaseIdxAndCount(header, ref payload, out diseaseIdx, out diseaseCount);
            if (hidden != null && IsHidden(diseaseIdx))
            {
                diseaseIdx = Sim.InvalidDiseaseIdx;
                diseaseCount = 0;
            }
        }

        /// <summary>A stored item's germs, or none when their type is hidden.</summary>
        private static DiseaseHeader VisibleHeader(DiseaseHeader header)
        {
            if (hidden != null && IsHidden(header.diseaseIdx))
            {
                header.diseaseIdx = Sim.InvalidDiseaseIdx;
                header.diseaseCount = 0;
            }
            return header;
        }

        /// <summary>A pipe's contents, with no germs when their type is hidden.</summary>
        private static ConduitFlow.ConduitContents VisibleContents(ConduitFlow.ConduitContents contents)
        {
            if (hidden != null && IsHidden(contents.diseaseIdx))
            {
                contents.diseaseIdx = Sim.InvalidDiseaseIdx;
                contents.diseaseCount = 0;
            }
            return contents;
        }

        private static void DiseaseSourceVisualizer_Show_Postfix(DiseaseSourceVisualizer __instance, HashedString mode)
        {
            try
            {
                if (hidden == null || mode != OverlayModes.Disease.ID || string.IsNullOrEmpty(__instance.alwaysShowDisease))
                {
                    return;
                }
                if (IsHidden(Db.Get().Diseases.GetIndex(new HashedString(__instance.alwaysShowDisease))))
                {
                    __instance.enabled = false;
                    if (__instance.visualizer != null)
                    {
                        __instance.visualizer.SetActive(false);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermOverlayFilter.Marker", e);
            }
        }

        // ---- Legend -----------------------------------------------------------------------------

        private static void PopulateGeneratedLegend_Postfix(OverlayLegend __instance)
        {
            try
            {
                if (instance.Active)
                {
                    AttachRows(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermOverlayFilter.Legend", e);
            }
        }

        /// <summary>Gives each germ row of the legend its click handler; rows of other overlays lose theirs.</summary>
        private static void AttachRows(OverlayLegend legend)
        {
            bool germs = legend.currentMode is OverlayModes.Disease;
            Dictionary<string, int> byName = germs ? DiseasesByName() : null;
            foreach (GameObject unit in legend.activeUnitObjs)
            {
                GermLegendRow row = unit.GetComponent<GermLegendRow>();
                LocText label = unit.GetComponentInChildren<LocText>();
                if (germs && label != null && byName.TryGetValue(label.text, out int diseaseIdx))
                {
                    if (row == null)
                    {
                        row = unit.AddComponent<GermLegendRow>();
                    }
                    row.Bind(diseaseIdx);
                }
                else if (row != null)
                {
                    row.Unbind();
                }
            }
        }

        /// <summary>Disease index by display name (the legend shows disease.Name); a name used twice maps to its first type.</summary>
        private static Dictionary<string, int> DiseasesByName()
        {
            var byName = new Dictionary<string, int>();
            Database.Diseases diseases = Db.Get().Diseases;
            for (int i = 0; i < diseases.Count; i++)
            {
                string name = diseases[i].Name;
                if (name != null && !byName.ContainsKey(name))
                {
                    byName.Add(name, i);
                }
            }
            return byName;
        }

        /// <summary>Shows the current choice on the germ rows of an open germ legend.</summary>
        private static void RefreshLegend()
        {
            OverlayLegend legend = OverlayLegend.Instance;
            if (legend == null || legend.activeUnitObjs == null || !(legend.currentMode is OverlayModes.Disease))
            {
                return;
            }
            foreach (GameObject unit in legend.activeUnitObjs)
            {
                GermLegendRow row = unit != null ? unit.GetComponent<GermLegendRow>() : null;
                if (row != null)
                {
                    row.Show();
                }
            }
        }

        /// <summary>Takes the click handlers off every pooled legend row and gives the germ rows their look back.</summary>
        private static void RemoveRows()
        {
            OverlayLegend legend = OverlayLegend.Instance;
            if (legend == null)
            {
                return;
            }
            foreach (List<GameObject> units in new[] { legend.activeUnitObjs, legend.inactiveUnitObjs })
            {
                if (units == null)
                {
                    continue;
                }
                foreach (GameObject unit in units)
                {
                    GermLegendRow row = unit != null ? unit.GetComponent<GermLegendRow>() : null;
                    if (row != null)
                    {
                        row.Remove();
                    }
                }
            }
        }

        /// <summary>
        /// A germ row of the legend: a click hides or shows its germ type. Hover lights the row; a hidden row shows a
        /// hollow swatch and a dimmed name. On a row another overlay uses it is unbound and does nothing.
        /// </summary>
        private sealed class GermLegendRow : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
        {
            private int diseaseIdx = -1;
            private Image icon;
            private Sprite swatch;
            private LocText label;
            private ToolTip tip;
            private string gameTip;
            private Image hover;

            public void Bind(int idx)
            {
                diseaseIdx = idx;
                Transform iconHolder = transform.Find("Icon");
                icon = iconHolder != null ? iconHolder.GetComponent<Image>() : null;
                swatch = icon != null ? icon.sprite : null;
                label = GetComponentInChildren<LocText>();
                tip = GetComponent<ToolTip>();
                gameTip = tip != null && tip.enabled && tip.multiStringCount > 0 ? tip.GetMultiString(0) : null;
                if (hover == null)
                {
                    hover = MakeHover();
                }
                hover.color = Color.clear;
                Show();
            }

            public void Unbind()
            {
                diseaseIdx = -1;
                if (hover != null)
                {
                    hover.color = Color.clear;
                }
            }

            /// <summary>Gives the row its game look back and destroys the handler.</summary>
            public void Remove()
            {
                if (diseaseIdx >= 0)
                {
                    if (icon != null && swatch != null)
                    {
                        icon.sprite = swatch;
                    }
                    if (label != null)
                    {
                        label.color = Color.white;
                    }
                    if (tip != null)
                    {
                        tip.SetSimpleTooltip(gameTip ?? "");
                        tip.enabled = gameTip != null;
                    }
                }
                if (hover != null)
                {
                    Destroy(hover.gameObject);
                }
                Destroy(this);
            }

            private Image MakeHover()
            {
                // Behind the swatch and name, over the whole row: lights on hover and catches clicks between them.
                GameObject go = new GameObject("GermFilterHover", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                go.transform.SetAsFirstSibling();
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                RectTransform rect = go.rectTransform();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                Image image = go.AddComponent<Image>();
                image.color = Color.clear;
                return image;
            }

            public void Show()
            {
                if (diseaseIdx < 0)
                {
                    return;
                }
                bool off = IsHidden(diseaseIdx);
                if (icon != null)
                {
                    icon.sprite = off ? UiGlyphs.Frame : swatch;
                }
                if (label != null)
                {
                    label.color = off ? UiPalette.Faint : Color.white;
                }
                if (tip != null)
                {
                    string hint = off ? (string)ShowHint : HideHint;
                    tip.SetSimpleTooltip(string.IsNullOrEmpty(gameTip) ? hint : gameTip + "\n" + hint);
                    tip.enabled = true;
                }
            }

            private bool Live => diseaseIdx >= 0 && instance.Active;

            public void OnPointerClick(PointerEventData eventData)
            {
                try
                {
                    if (!Live || eventData.button != PointerEventData.InputButton.Left)
                    {
                        return;
                    }
                    KFMOD.PlayUISound(GlobalAssets.GetSound("HUD_Click"));
                    Toggle(diseaseIdx);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("GermOverlayFilter.Click", e);
                }
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (Live && hover != null)
                {
                    hover.color = UiPalette.InlineHover;
                }
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (hover != null)
                {
                    hover.color = Color.clear;
                }
            }
        }
    }
}
