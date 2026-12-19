using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Research screen's side panel while the queue is on: a Queue box at the top lists the queued technologies in
    /// research order (the numbers of the badges on the tree's cards), the one being researched outlined in orange with
    /// its progress; a row click centres the tree on its card, its × cancels it, "Cancel all" empties the queue. Under it
    /// the game's preset filter buttons fold into a Presets drop-down, so the list keeps its room. The zoom buttons take
    /// the width of the top bar's icon buttons. Off, every change is taken back.
    /// </summary>
    internal sealed partial class ResearchQueue
    {
        private static LocString QueueTitle = "QUEUE";
        private static LocString CancelAllLabel = "Cancel all";
        private static LocString RowTooltip = "Click to show it in the tree.";
        private static LocString CancelRowTooltip = "Cancel it, with any queued research that needs it.";
        private static LocString PresetsLabel = "Presets";
        private static LocString PresetsActiveLabel = "Presets: {0}";

        private const string PanelName = "GravitasToolkitResearchQueuePanel";
        private const string PresetsButtonName = "GravitasToolkitResearchPresets";
        private const string SpacerName = "GravitasToolkitResearchPresetsSpacer";
        private const float PanelWidth = 435f;
        private const float RowHeight = 36f;
        private const float RowGap = 3f;
        private const int VisibleRows = 4;
        private const float HeaderHeight = 32f;
        private const float ZoomButtonWidth = 40f;

        private static readonly Color PanelColour = new Color32(0x34, 0x38, 0x47, 0xff);
        private static readonly Color RowColour = new Color32(0x3c, 0x40, 0x52, 0xff);
        private static readonly Color RowHoverColour = new Color32(0x47, 0x4c, 0x61, 0xff);
        private static readonly Color Edge = new Color32(0x23, 0x25, 0x2f, 0xff);
        private static readonly Color Current = new Color32(0xff, 0xb0, 0x3b, 0xff);
        private static readonly Color CurrentNumber = new Color32(0xc0, 0x66, 0x2a, 0xff);
        private static readonly Color NumberColour = new Color32(0x87, 0x45, 0x66, 0xff);
        private static readonly Color TrackColour = new Color32(0x85, 0x85, 0x85, 0xff);
        private static readonly Color PointsColour = new Color32(0xd8, 0xda, 0xe4, 0xff);
        private static readonly Color CrossColour = new Color32(0xe9, 0xb8, 0xc9, 0xff);
        private static readonly Color DropColour = new Color32(0x3c, 0x40, 0x52, 0xff);

        /// <summary>What the side panel looked like before it was changed, to put it back.</summary>
        private sealed class PanelState
        {
            public RectTransform Panel;
            public OniKit.Ui.UiScroll Scroll;
            public RectTransform SearchAndFilters;
            public RectTransform OtherFilters;
            public int OtherFiltersIndex;
            public LayoutElement SearchLayout;
            public float SearchPreferred;
            public float SearchMin;
            public MultiToggle Presets;
            public LocText PresetsText;
            public GameObject Spacer;
            public Image DropBack;
            public GameObject DropLabel;
            public LayoutElement[] Zoom;
            public float ZoomWidth;
            public RectOffset DropPadding;
            public bool DropOpen;
            public bool Applied;
        }

        private static PanelState panel;
        private static ResearchScreenSideBar panelOwner;

        private static void UpdateSidePanel(ResearchScreen screen, bool active)
        {
            ResearchScreenSideBar side = screen.sideBar;
            if (side == null)
            {
                return;
            }
            if (panelOwner != side)
            {
                // A new colony has a new screen; the old one's objects went with it.
                panel = null;
                panelOwner = side;
            }
            if (!active)
            {
                if (panel != null && panel.Applied)
                {
                    Restore(panel);
                }
                return;
            }
            if (panel == null)
            {
                panel = Build(screen);
                if (panel == null)
                {
                    return;
                }
            }
            if (!panel.Applied)
            {
                Apply(panel);
            }
            FillQueue(screen, panel);
            RefreshPresets(side);
        }

        // ---- Building and taking back ------------------------------------------------------------

        private static PanelState Build(ResearchScreen screen)
        {
            ResearchScreenSideBar side = screen.sideBar;
            Transform content = side.transform.Find("Content");
            Transform projects = content != null ? content.Find("Projects") : null;
            RectTransform search = projects != null ? projects.Find("SearchAndFilters") as RectTransform : null;
            RectTransform other = search != null ? search.Find("OtherFilters") as RectTransform : null;
            Transform completion = search != null ? search.Find("CompletionFilters") : null;
            if (other == null || completion == null || side.availableFilter == null)
            {
                Log.Warn("ResearchQueue: the Research side panel's layout is not the expected one; the queue box is not shown");
                return null;
            }
            PanelState state = new PanelState
            {
                SearchAndFilters = search,
                OtherFilters = other,
                OtherFiltersIndex = other.GetSiblingIndex(),
                SearchLayout = search.GetComponent<LayoutElement>(),
            };
            if (state.SearchLayout != null)
            {
                state.SearchPreferred = state.SearchLayout.preferredHeight;
                state.SearchMin = state.SearchLayout.minHeight;
            }

            // The queue box, first in the panel's content.
            RectTransform box = OniKit.Ui.UiKit.Rect(content, PanelName);
            box.SetSiblingIndex(projects.GetSiblingIndex());
            OniKit.Ui.UiKit.Image(box, PanelColour);
            box.gameObject.AddComponent<LayoutElement>();
            OniKit.Ui.UiKit.Rule(box, "Line", 0f, 0f, PanelWidth, 2f, Edge);
            LocText title = OniKit.Ui.UiKit.Text(box, "Title", QueueTitle, OniKit.Ui.UiText.Head(16, OniKit.Ui.UiPalette.Caption), TextAlignmentOptions.Left);
            OniKit.Ui.UiKit.Place(title.rectTransform, 10f, 6f, 200f, HeaderHeight - 4f);
            float cancelW = OniKit.Ui.UiButton.WidthFor(CancelAllLabel, 14, 90f);
            OniKit.Ui.UiButton.Create(box, "CancelAll", CancelAllLabel, null, PanelWidth - cancelW - 8f, 6f, cancelW, HeaderHeight - 6f,
                CancelAll, null, OniKit.Ui.UiButtonKind.Pink, 14);
            state.Scroll = OniKit.Ui.UiScroll.Create(box, "Rows", 4f, HeaderHeight + 6f, PanelWidth - 8f, RowHeight);
            state.Panel = box;

            // The Presets button at the right end of All / Next / Completed: a copy of Next.
            GameObject spacer = new GameObject(SpacerName, typeof(RectTransform));
            spacer.transform.SetParent(completion, false);
            spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;
            state.Spacer = spacer;
            GameObject presets = Util.KInstantiateUI(side.availableFilter.gameObject, completion.gameObject, force_active: true);
            presets.name = PresetsButtonName;
            presets.transform.SetAsLastSibling();
            MultiToggle toggle = presets.GetComponent<MultiToggle>();
            toggle.onClick = TogglePresets;
            state.Presets = toggle;
            state.PresetsText = presets.GetComponentInChildren<LocText>();

            // The drop-down: the preset buttons' own block, laid over the list.
            Transform label = other.Find("Label");
            state.DropLabel = label != null ? label.gameObject : null;
            state.DropBack = other.GetComponent<Image>();
            if (state.DropBack == null)
            {
                other.gameObject.AddComponent<CanvasRenderer>();
                state.DropBack = other.gameObject.AddComponent<Image>();
                state.DropBack.color = DropColour;
                state.DropBack.sprite = PeterHan.PLib.UI.PUITuning.Images.ButtonBorder;
                state.DropBack.type = Image.Type.Sliced;
            }
            state.DropBack.enabled = false;
            // Drawn over the list, which has a canvas of its own.
            Canvas canvas = other.gameObject.AddOrGet<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 50;
            other.gameObject.AddOrGet<GraphicRaycaster>();

            KButton zoomOut = screen.zoomOutButton;
            KButton zoomIn = screen.zoomInButton;
            if (zoomOut != null && zoomIn != null)
            {
                state.Zoom = new[] { zoomOut.GetComponent<LayoutElement>(), zoomIn.GetComponent<LayoutElement>() };
                state.ZoomWidth = state.Zoom[0] != null ? state.Zoom[0].preferredWidth : 0f;
            }
            return state;
        }

        private static void Apply(PanelState state)
        {
            state.Applied = true;
            state.Spacer.SetActive(true);
            state.Presets.gameObject.SetActive(true);
            // Out of its column, so the list starts right under All / Next / Completed.
            RectTransform other = state.OtherFilters;
            LayoutElement layout = other.GetComponent<LayoutElement>() ?? other.gameObject.AddComponent<LayoutElement>();
            float freed = other.rect.height + SpacingOf(state.SearchAndFilters);
            layout.ignoreLayout = true;
            if (state.SearchLayout != null)
            {
                state.SearchLayout.preferredHeight = Mathf.Max(0f, state.SearchPreferred - freed);
                state.SearchLayout.minHeight = Mathf.Min(state.SearchMin, state.SearchLayout.preferredHeight);
            }
            if (state.DropLabel != null)
            {
                state.DropLabel.SetActive(false);
            }
            SetDropOpen(state, false);
            if (state.Zoom != null)
            {
                foreach (LayoutElement zoom in state.Zoom)
                {
                    if (zoom != null)
                    {
                        zoom.preferredWidth = ZoomButtonWidth;
                        zoom.minWidth = ZoomButtonWidth;
                    }
                }
            }
        }

        private static void Restore(PanelState state)
        {
            state.Applied = false;
            if (state.Panel != null)
            {
                state.Panel.gameObject.SetActive(false);
            }
            state.Spacer.SetActive(false);
            state.Presets.gameObject.SetActive(false);
            RectTransform other = state.OtherFilters;
            other.SetParent(state.SearchAndFilters, false);
            other.SetSiblingIndex(state.OtherFiltersIndex);
            LayoutElement layout = other.GetComponent<LayoutElement>();
            if (layout != null)
            {
                layout.ignoreLayout = false;
            }
            other.gameObject.SetActive(true);
            state.DropBack.enabled = false;
            VerticalLayoutGroup group = other.GetComponent<VerticalLayoutGroup>();
            if (group != null && state.DropPadding != null)
            {
                group.padding = state.DropPadding;
            }
            Canvas canvas = other.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.overrideSorting = false;
            }
            if (state.DropLabel != null)
            {
                state.DropLabel.SetActive(true);
            }
            if (state.SearchLayout != null)
            {
                state.SearchLayout.preferredHeight = state.SearchPreferred;
                state.SearchLayout.minHeight = state.SearchMin;
            }
            if (state.Zoom != null)
            {
                foreach (LayoutElement zoom in state.Zoom)
                {
                    if (zoom != null)
                    {
                        zoom.preferredWidth = state.ZoomWidth;
                        zoom.minWidth = state.ZoomWidth;
                    }
                }
            }
            LayoutRebuilder.MarkLayoutForRebuild(state.SearchAndFilters);
        }

        private static float SpacingOf(Transform t)
        {
            VerticalLayoutGroup group = t.GetComponent<VerticalLayoutGroup>();
            return group != null ? group.spacing : 0f;
        }

        // ---- Queue box -----------------------------------------------------------------------------

        private static void FillQueue(ResearchScreen screen, PanelState state)
        {
            RectTransform box = state.Panel;
            if (order.Count == 0)
            {
                box.gameObject.SetActive(false);
                return;
            }
            box.gameObject.SetActive(true);
            RectTransform content = state.Scroll.Content;
            OniKit.Ui.UiKit.DestroyChildren(content);
            float contentH = order.Count * (RowHeight + RowGap) - RowGap;
            float viewH = Mathf.Min(order.Count, VisibleRows) * (RowHeight + RowGap) - RowGap;
            state.Scroll.Resize(4f, HeaderHeight + 6f, PanelWidth - 8f, viewH);
            state.Scroll.ContentHeight = contentH;
            float rowW = PanelWidth - 8f - (state.Scroll.Overflowing ? OniKit.Ui.UiScroll.BarWidth + 2f : 0f);
            Tech current = Research.Instance.GetActiveResearch()?.tech;
            for (int i = 0; i < order.Count; i++)
            {
                AddRow(screen, content, order[i], i + 1, i * (RowHeight + RowGap), rowW, order[i] == current);
            }
            float height = HeaderHeight + 6f + viewH + 8f;
            LayoutElement layout = box.GetComponent<LayoutElement>();
            layout.minHeight = height;
            layout.preferredHeight = height;
            layout.flexibleHeight = 0f;
        }

        private static void AddRow(ResearchScreen screen, RectTransform parent, Tech tech, int number, float y, float w, bool current)
        {
            RectTransform row = OniKit.Ui.UiKit.Rect(parent, tech.Id);
            OniKit.Ui.UiKit.Place(row, 0f, y, w, RowHeight);
            OniKit.Ui.UiKit.Image(row, current ? Current : Edge);
            RectTransform inner = OniKit.Ui.UiKit.Fill(row, "Back", 2f, 2f, 2f, 2f);
            Image back = OniKit.Ui.UiKit.Image(inner, RowColour, null, true);
            float h = RowHeight - 4f;
            float iw = w - 4f;

            RectTransform square = OniKit.Ui.UiKit.Rect(inner, "Number");
            OniKit.Ui.UiKit.Place(square, 0f, 0f, 30f, h);
            OniKit.Ui.UiKit.Image(square, current ? CurrentNumber : NumberColour);
            LocText num = OniKit.Ui.UiKit.Text(square, "Text", number.ToString(), OniKit.Ui.UiText.Head(18, Color.white), TextAlignmentOptions.Center);
            OniKit.Ui.UiKit.Stretch(num.rectTransform);

            // Points, right to left, before the cross.
            const float crossSize = 16f;
            float x = iw - 8f - crossSize - 8f;
            TechInstance instance = Research.Instance.GetTechInstance(tech.Id);
            List<ResearchType> types = Research.Instance.researchTypes.Types;
            TextStyleSetting pointsStyle = OniKit.Ui.UiText.Body(13, PointsColour);
            for (int i = types.Count - 1; i >= 0; i--)
            {
                ResearchType type = types[i];
                if (!tech.costsByResearchTypeID.TryGetValue(type.id, out float cost) || cost <= 0f)
                {
                    continue;
                }
                float done = instance != null && instance.progressInventory.PointsByTypeID.TryGetValue(type.id, out float p) ? p : 0f;
                string text = Mathf.FloorToInt(done) + "/" + Mathf.RoundToInt(cost);
                float tw = OniKit.Ui.UiText.Width(text, pointsStyle) + 2f;
                x -= tw;
                LocText points = OniKit.Ui.UiKit.Text(inner, "Points" + i, text, pointsStyle, TextAlignmentOptions.Left);
                OniKit.Ui.UiKit.Place(points.rectTransform, x, 0f, tw, h);
                x -= 18f;
                OniKit.Ui.UiKit.Icon(inner, "Type" + i, type.sprite, type.color, x, (h - 16f) / 2f, 16f);
                x -= 8f;
            }
            LocText name = OniKit.Ui.UiKit.Text(inner, "Name", OniKit.Ui.UiText.Plain(tech.Name), OniKit.Ui.UiText.Head(16, Color.white), TextAlignmentOptions.Left);
            OniKit.Ui.UiKit.Place(name.rectTransform, 40f, 0f, Mathf.Max(20f, x - 40f), h);

            Image cross = OniKit.Ui.UiKit.Icon(inner, "Cancel", Assets.GetSprite("cancel"), CrossColour, iw - 8f - crossSize, (h - crossSize) / 2f, crossSize);
            cross.raycastTarget = true;
            cross.enabled = false;
            OniKit.Ui.UiKit.Tip(cross.gameObject, CancelRowTooltip);
            OniKit.Ui.UiPointer crossPointer = cross.gameObject.AddComponent<OniKit.Ui.UiPointer>();
            crossPointer.Clicked = () => CancelFromPanel(tech);

            if (current && instance != null)
            {
                RectTransform track = OniKit.Ui.UiKit.Rect(inner, "Track");
                OniKit.Ui.UiKit.Place(track, 30f, h - 3f, iw - 30f, 3f);
                OniKit.Ui.UiKit.Image(track, TrackColour);
                RectTransform fill = OniKit.Ui.UiKit.Rect(track, "Fill");
                OniKit.Ui.UiKit.Place(fill, 0f, 0f, (iw - 30f) * Mathf.Clamp01(instance.GetTotalPercentageComplete()), 3f);
                OniKit.Ui.UiKit.Image(fill, Current);
            }

            OniKit.Ui.UiKit.Tip(inner.gameObject, RowTooltip);
            OniKit.Ui.UiPointer pointer = inner.gameObject.AddComponent<OniKit.Ui.UiPointer>();
            pointer.Hovered = over =>
            {
                back.color = over ? RowHoverColour : RowColour;
                cross.enabled = over;
            };
            pointer.Clicked = () =>
            {
                try
                {
                    OniKit.Ui.UiKit.Click();
                    screen.ZoomToTech(tech.Id);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("ResearchQueue.Panel.Zoom", e);
                }
            };
        }

        private static void CancelFromPanel(Tech tech)
        {
            try
            {
                OniKit.Ui.UiKit.Click();
                Cancel(tech);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.Panel.Cancel", e);
            }
        }

        // ---- Presets drop-down ---------------------------------------------------------------------

        private static void TogglePresets()
        {
            try
            {
                if (panel != null && panel.Applied)
                {
                    SetDropOpen(panel, !panel.DropOpen);
                    RefreshPresets(panelOwner);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.Panel.Presets", e);
            }
        }

        /// <summary>
        /// Shows or hides the preset buttons. Open, they lie over the top of the list: moved to the end of the projects
        /// column (drawn last) and placed under All / Next / Completed.
        /// </summary>
        private static void SetDropOpen(PanelState state, bool open)
        {
            state.DropOpen = open;
            RectTransform other = state.OtherFilters;
            if (!open)
            {
                other.gameObject.SetActive(false);
                return;
            }
            Transform projects = state.SearchAndFilters.parent;
            other.SetParent(projects, false);
            other.SetAsLastSibling();
            other.anchorMin = new Vector2(0f, 1f);
            other.anchorMax = new Vector2(1f, 1f);
            other.pivot = new Vector2(0.5f, 1f);
            float top = -state.SearchAndFilters.anchoredPosition.y + state.SearchAndFilters.rect.height * (1f - state.SearchAndFilters.pivot.y);
            other.anchoredPosition = new Vector2(0f, -top);
            VerticalLayoutGroup group = other.GetComponent<VerticalLayoutGroup>();
            if (group != null)
            {
                state.DropPadding = state.DropPadding ?? group.padding;
                group.padding = new RectOffset(4, 4, 4, 4);
            }
            RectTransform grid = other.Find("SearchFilterButtons") as RectTransform;
            float gridHeight = grid != null ? LayoutUtility.GetPreferredHeight(grid) : 0f;
            other.sizeDelta = new Vector2(-8f, (gridHeight > 0f ? gridHeight : 84f) + 8f);
            state.DropBack.enabled = true;
            other.gameObject.SetActive(true);
            Canvas canvas = other.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = 50;
            }
        }

        /// <summary>The Presets button says which preset filters the list, and is pink while one does.</summary>
        private static void RefreshPresets(ResearchScreenSideBar side)
        {
            if (panel == null || !panel.Applied || side != panelOwner)
            {
                return;
            }
            string active = null;
            foreach (KeyValuePair<string, bool> pair in side.filterStates)
            {
                if (pair.Value)
                {
                    active = Strings.Get("STRINGS.UI.RESEARCHSCREEN.FILTER_BUTTONS." + pair.Key.ToUpperInvariant()).String;
                    break;
                }
            }
            if (panel.PresetsText != null)
            {
                panel.PresetsText.SetText(active == null ? (string)PresetsLabel : string.Format(PresetsActiveLabel, active));
            }
            panel.Presets.ChangeState(active != null || panel.DropOpen ? 1 : 0);
        }

        // A preset picked, or the search typed or cleared: the drop-down closes and the Presets button follows.
        private static void SetTextFilter_Postfix(ResearchScreenSideBar __instance)
        {
            try
            {
                if (instance.Active && panel != null && __instance == panelOwner)
                {
                    if (panel.Applied && panel.DropOpen)
                    {
                        SetDropOpen(panel, false);
                    }
                    RefreshPresets(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.Panel.SetTextFilter", e);
            }
        }
    }
}
