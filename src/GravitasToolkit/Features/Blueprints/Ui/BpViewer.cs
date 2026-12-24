using System;
using System.Collections;
using System.Collections.Generic;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The one small viewer window: title bar (move by dragging, double-click to park at the nearest
    /// edge and back), layer buttons (one selection model), the drawing (pan by dragging, zoom with the wheel or
    /// −/+/Fit, a hover line, click a part for its card), a side bar with Details / Steps / Materials / Place, and the
    /// Place button. Resizable from every edge and corner (visible grip), minimum 320×240 of drawing; it can be
    /// slid mostly off screen keeping a grab strip. Geometry and the side bar's state live in the options file
    /// (<see cref="BlueprintsWindowState"/>), re-validated whenever applied. No per-frame work except a hover check
    /// while the pointer is over the drawing. Edit mode: BpViewer.Edit.cs.
    /// </summary>
    internal sealed partial class BpViewer : MonoBehaviour
    {
        public const float SideWidth = 224f;
        private const float MinW = 320f;
        private const float MinH = 240f;
        private const float TitleH = 28f;
        private const float FootH = 30f;
        private const float Strip = 48f;
        private const float StripLeft = 130f;
        private const float DefaultX = 300f;
        private const float DefaultY = 52f;
        private const float MinCell = 3f;
        private const float MaxCell = 72f;

        public LibraryEntry Entry { get; private set; }

        public Blueprint Blueprint { get; private set; }

        public BlueprintAnalysis Analysis { get; private set; }

        public bool PlacingAll;

        // Selection model: a mask; All == every present layer.
        public byte Present { get; private set; }

        public byte Selection { get; private set; }

        public bool AllSelected => Selection == Present;

        public readonly List<int> Highlight = new List<int>();

        public string HighlightKey;

        public Vector2I? SelectedCell { get; private set; }

        public MaterialChoices Materials { get; } = new MaterialChoices();

        public string ChooserOpen;

        public bool PowerOpen;

        public bool ReasonsOpen;

        public string Tab = "details";

        /// <summary>Parts the file held that could not be read (a line in the Details tab; no floating notice).</summary>
        public int DroppedParts;

        /// <summary>Why placing could not start (a line at the top of the Place tab), or null.</summary>
        public string PlaceError;

        /// <summary>Why "Show in Explorer" failed (a line under that link in the Details tab), or null.</summary>
        public string RevealError;

        private BpRenderer drawingRenderer;
        private RectTransform rootRt;
        private RectTransform window;
        private RectTransform body;
        private RectTransform mainColumn;
        private RectTransform layerBar;
        private RectTransform viewport;
        private RawImage image;
        private RectTransform overlay;
        private Image hoverBox;
        private Image selectBox;
        private RectTransform legend;
        private RectTransform labelHost;
        private readonly List<LocText> labelPool = new List<LocText>();
        private RectTransform footer;
        private LocText hoverText;
        private UiButton placeButton;
        private LocText titleText;
        private RectTransform warnBadge;
        private LocText warnText;
        private RectTransform sidePanel;
        private UiButton sideHandle;
        private Image sideHandleArrow;
        private BpViewerSide side;
        private readonly List<UiButton> layerButtons = new List<UiButton>();
        private readonly List<BlueprintLayer> layerOrder = new List<BlueprintLayer>();
        private readonly List<GameObject> layerTicks = new List<GameObject>();
        private float layerBarHeight = 32f;
        private bool narrow;

        // View transform: top-left of the blueprint in viewport units (x right, y down), units per cell.
        private float ox;
        private float oy;
        private float cs = 12f;
        private Vector2I? hoverCell;
        private Coroutine hoverTick;
        private bool panning;
        private Vector2 panStart;
        private Vector2 panOrigin;

        // Window move/resize.
        private string dragKind;
        private Vector2 dragStart;
        private float gx;
        private float gy;
        private float gw;
        private float gh;
        private bool hidden;

        private static BlueprintsWindowState Geo
        {
            get
            {
                Options options = Options.Instance;
                if (options.BlueprintsWindow == null)
                {
                    options.BlueprintsWindow = new BlueprintsWindowState();
                }
                return options.BlueprintsWindow;
            }
        }

        public static string ShortName(BlueprintLayer layer)
        {
            switch (layer)
            {
                case BlueprintLayer.Tiles:
                    return T.ShortTiles;
                case BlueprintLayer.Background:
                    return T.ShortBackground;
                case BlueprintLayer.Buildings:
                    return T.ShortBuildings;
                case BlueprintLayer.LiquidPipes:
                    return T.ShortLiquid;
                case BlueprintLayer.GasPipes:
                    return T.ShortGas;
                case BlueprintLayer.ConveyorRails:
                    return T.ShortConveyor;
                case BlueprintLayer.PowerWires:
                    return T.ShortPower;
                default:
                    return T.ShortAutomation;
            }
        }

        public static BpViewer Create(RectTransform root, LibraryEntry entry, Blueprint bp)
        {
            RectTransform rt = UiKit.Rect(root, "BlueprintsViewer");
            BpViewer viewer = rt.gameObject.AddComponent<BpViewer>();
            viewer.rootRt = root;
            viewer.window = rt;
            viewer.Entry = entry;
            viewer.Blueprint = bp;
            viewer.Analysis = BlueprintAnalysis.For(bp);
            viewer.Analysis.Recheck();
            viewer.Present = viewer.Analysis.PresentLayers();
            viewer.Selection = viewer.Present;
            // A blueprint always opens on Details (size, position and side bar are remembered).
            viewer.Tab = "details";
            viewer.drawingRenderer = new BpRenderer(bp);
            viewer.Build();
            viewer.Apply(true);
            viewer.Redraw();
            viewer.Fit();
            return viewer;
        }

        public void Destroy()
        {
            if (hoverTick != null)
            {
                StopCoroutine(hoverTick);
            }
            drawingRenderer?.Release();
            drawingRenderer = null;
            if (window != null)
            {
                UnityEngine.Object.Destroy(window.gameObject);
            }
        }

        private void OnDestroy()
        {
            drawingRenderer?.Release();
            drawingRenderer = null;
        }

        // ---- Building ----------------------------------------------------------------------------------------

        private void Build()
        {
            UiKit.Panel(window, Color.black, true);
            RectTransform inner = UiKit.Fill(window, "Inner", 2f, 2f, 2f, 2f);
            UiKit.Panel(inner, UiPalette.Win, true);

            // Title bar.
            RectTransform title = UiKit.Rect(inner, "Title");
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = new Vector2(1f, 1f);
            title.pivot = new Vector2(0f, 1f);
            title.offsetMin = new Vector2(0f, -TitleH);
            title.offsetMax = Vector2.zero;
            UiKit.Image(title, UiPalette.Pink, null, true);
            UiKit.Icon(title, "Icon", BpIcons.Blueprint, Color.white, 8f, 6f, 16f);
            titleText = UiKit.Text(title, "Name", DisplayName.ToUpperInvariant(), UiText.Head(15, UiPalette.Text, true));
            UiKit.Stretch(titleText.rectTransform, 30f, 0f, 120f, 0f);
            warnBadge = UiKit.Rect(title, "Warn");
            UiKit.Image(warnBadge, BpColors.BadgeShade, UiGlyphs.Pill, true);
            warnText = UiKit.Text(warnBadge, "Text", string.Empty, UiText.Body(11, BpColors.WarnBarText), TextAlignmentOptions.Center);
            UiKit.Stretch(warnText.rectTransform, 4f, 0f, 4f, 0f);
            UiButton close = UiButton.Create(title, "Close", null, UiGlyphs.Close, 0f, 0f, 26f, 20f, CloseClicked, T.Close, UiButtonKind.Blue, 12);
            RectTransform closeRt = (RectTransform)close.transform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-4f, -4f);
            UiPointer titlePointer = title.gameObject.AddComponent<UiPointer>();
            titlePointer.BeginDrag = e => BeginWindowDrag("move", e);
            titlePointer.Dragging = e => WindowDrag(e);
            titlePointer.EndDrag = e => EndWindowDrag();
            titlePointer.Click = e =>
            {
                if (e.button == PointerEventData.InputButton.Left && e.clickCount == 2)
                {
                    ToggleParked();
                }
            };

            body = UiKit.Fill(inner, "Body", 0f, TitleH, 0f, 0f);
            mainColumn = UiKit.Rect(body, "Main");
            layerBar = UiKit.Rect(mainColumn, "Layers");
            UiKit.Image(layerBar, UiPalette.Toolbar);
            BuildLayerButtons();

            viewport = UiKit.Rect(mainColumn, "Drawing");
            UiKit.Image(viewport, BpColors.Canvas, null, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform imageRt = UiKit.Rect(viewport, "Image");
            imageRt.gameObject.AddComponent<CanvasRenderer>();
            image = imageRt.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            overlay = UiKit.Fill(viewport, "Overlay");
            hoverBox = UiKit.Image(UiKit.Rect(overlay, "Hover"), Color.white, UiGlyphs.Outline);
            hoverBox.gameObject.SetActive(false);
            selectBox = UiKit.Image(UiKit.Rect(overlay, "Selected"), UiPalette.PinkActive, UiGlyphs.Outline);
            selectBox.gameObject.SetActive(false);
            labelHost = UiKit.Fill(overlay, "Labels");
            legend = UiKit.Rect(overlay, "Legend");
            legend.anchorMin = legend.anchorMax = new Vector2(0f, 0f);
            legend.pivot = new Vector2(0f, 0f);
            legend.gameObject.SetActive(false);
            UiPointer drawPointer = viewport.gameObject.AddComponent<UiPointer>();
            drawPointer.BeginDrag = BeginPan;
            drawPointer.Dragging = Pan;
            drawPointer.EndDrag = e =>
            {
                panning = false;
                if (removing)
                {
                    EndRemove();
                }
            };
            drawPointer.Click = DrawingClicked;
            drawPointer.Scroll = e =>
            {
                Vector2 local = ViewLocal(e.position);
                Zoom(e.scrollDelta.y > 0f ? 1.15f : 1f / 1.15f, local);
            };
            drawPointer.Enter = e =>
            {
                if (hoverTick == null)
                {
                    hoverTick = StartCoroutine(HoverTick());
                }
            };
            sideHandle = UiButton.Create(viewport, "SideHandle", null, null, 0f, 0f, 13f, 46f, () => ToggleSideBar(), null, UiButtonKind.Blue, 12);
            sideHandle.Background.color = WindowColors.SectionHead;
            RectTransform handleRt = (RectTransform)sideHandle.transform;
            handleRt.anchorMin = handleRt.anchorMax = new Vector2(1f, 0.5f);
            handleRt.pivot = new Vector2(1f, 0.5f);
            handleRt.anchoredPosition = Vector2.zero;
            sideHandleArrow = UiKit.Icon(handleRt, "Arrow", UiGlyphs.ChevronLeft, BpColors.HandleArrow, 2f, 17f, 10f);

            footer = UiKit.Rect(mainColumn, "Footer");
            UiKit.Image(footer, UiPalette.Footer);
            hoverText = UiKit.Text(footer, "Hover", string.Empty, UiText.Body(12, UiPalette.Soft));
            UiButton zoomOut = UiButton.Create(footer, "ZoomOut", null, BpIcons.ZoomOut, 0f, 4f, 26f, 22f, () => Zoom(1f / 1.25f, null), T.ZoomOut, UiButtonKind.Blue, 12);
            UiButton zoomIn = UiButton.Create(footer, "ZoomIn", null, BpIcons.ZoomIn, 0f, 4f, 26f, 22f, () => Zoom(1.25f, null), T.ZoomIn, UiButtonKind.Blue, 12);
            UiButton fit = UiButton.Create(footer, "Fit", T.Fit, null, 0f, 4f, 30f, 22f, Fit, T.FitTooltip, UiButtonKind.Blue, 12);
            placeButton = UiButton.Create(footer, "Place", T.Place, null, 0f, 3f, 64f, 24f, PlaceClicked, T.PlaceAllTooltip, UiButtonKind.Pink, 14);
            editButton = UiButton.Create(footer, "Edit", T.Edit, null, 0f, 4f, 40f, 22f, EditClicked, T.EditTooltip, UiButtonKind.Blue, 12);
            BuildEditBar();
            footerButtons = new[] { (RectTransform)zoomOut.transform, (RectTransform)zoomIn.transform, (RectTransform)fit.transform };

            sidePanel = UiKit.Rect(body, "Side");
            UiKit.Image(sidePanel, BpColors.Panel, null, true);
            UiKit.Rule(sidePanel, "Edge", 0f, 0f, 1f, 4000f, BpColors.Line);
            side = new BpViewerSide(this, sidePanel);

            BuildResizeHandles(inner);
        }

        private RectTransform[] footerButtons;

        private void BuildResizeHandles(RectTransform inner)
        {
            Handle("n", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(8f, -3f), new Vector2(-8f, 4f));
            Handle("s", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, -4f), new Vector2(-8f, 3f));
            Handle("e", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3f, 8f), new Vector2(4f, -8f));
            Handle("w", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-4f, 8f), new Vector2(3f, -8f));
            Handle("ne", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-9f, -9f), new Vector2(4f, 4f));
            Handle("nw", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-4f, -9f), new Vector2(9f, 4f));
            Handle("sw", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(-4f, -4f), new Vector2(9f, 9f));
            RectTransform grip = Handle("se", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 0f), new Vector2(0f, 16f));
            Image gripImage = grip.GetComponent<Image>();
            gripImage.sprite = BpGlyphs.Grip;
            gripImage.color = BpColors.Muted;
            UiKit.Tip(grip.gameObject, T.ResizeTooltip);
        }

        private RectTransform Handle(string kind, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rt = UiKit.Rect(window, "Resize_" + kind);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            UiKit.Image(rt, Color.clear, null, true);
            UiPointer pointer = rt.gameObject.AddComponent<UiPointer>();
            pointer.BeginDrag = e => BeginWindowDrag(kind, e);
            pointer.Dragging = e => WindowDrag(e);
            pointer.EndDrag = e => EndWindowDrag();
            return rt;
        }

        private void BuildLayerButtons()
        {
            foreach (UiButton b in layerButtons)
            {
                UnityEngine.Object.Destroy(b.gameObject);
            }
            layerButtons.Clear();
            layerOrder.Clear();
            layerTicks.Clear();
            int[] counts = Analysis.CountByLayer();
            UiButton all = UiButton.Create(layerBar, "All", T.All, null, 0f, 0f, 36f, 24f, SelectAll, null, UiButtonKind.Blue, 13);
            layerButtons.Add(all);
            foreach (BlueprintLayer layer in BlueprintLayers.BuildOrder)
            {
                if (!BlueprintLayers.Contains(Present, layer))
                {
                    continue;
                }
                BlueprintLayer captured = layer;
                UiButton button = UiButton.Create(layerBar, "Layer", ShortName(layer), BpIcons.Layer(layer), 0f, 0f, 80f, 24f, () => ToggleLayer(captured), null, UiButtonKind.Blue, 11);
                layerButtons.Add(button);
                layerOrder.Add(layer);
                RectTransform tick = UiKit.Rect(button.transform, "Tick");
                tick.anchorMin = tick.anchorMax = new Vector2(1f, 1f);
                tick.pivot = new Vector2(0.5f, 0.5f);
                tick.anchoredPosition = new Vector2(-2f, -1f);
                tick.sizeDelta = new Vector2(13f, 13f);
                UiKit.Image(tick, UiPalette.Ok, UiGlyphs.Dot);
                RectTransform mark = UiKit.Fill(tick, "Mark", 2f, 2f, 2f, 2f);
                UiKit.Image(mark, BpColors.CheckMark, UiGlyphs.Check);
                UiKit.Tip(tick.gameObject, T.LayerPlaced);
                layerTicks.Add(tick.gameObject);
                SetLayerTooltip(button, layer, counts[(int)layer]);
            }
        }

        private void SetLayerTooltip(UiButton button, BlueprintLayer layer, int count)
        {
            bool on = !AllSelected && BlueprintLayers.Contains(Selection, layer);
            UiKit.Tip(button.gameObject, string.Format(T.LayerTooltipFormat, BlueprintLayers.DisplayName(layer), count, on ? T.LayerRemove : T.LayerAdd));
        }

        // ---- Geometry ----------------------------------------------------------------------------------------

        private float Total(BlueprintsWindowState g) => g.Width + (g.SideBarOpen ? SideWidth : 0f);

        /// <summary>Clamps the saved geometry to the screen (a grab strip always stays visible) and lays out.</summary>
        private void Apply(bool refit)
        {
            BlueprintsWindowState g = Geo;
            float screenW = rootRt.rect.width;
            float screenH = rootRt.rect.height;
            float extra = g.SideBarOpen ? SideWidth : 0f;
            if (float.IsNaN(g.Width) || g.Width < MinW)
            {
                g.Width = Mathf.Max(MinW, float.IsNaN(g.Width) ? 600f : g.Width);
            }
            if (float.IsNaN(g.Height) || g.Height < MinH)
            {
                g.Height = Mathf.Max(MinH, float.IsNaN(g.Height) ? 440f : g.Height);
            }
            g.Width = Mathf.Max(MinW, Mathf.Min(screenW - extra, g.Width));
            g.Height = Mathf.Max(MinH, Mathf.Min(screenH, g.Height));
            if (float.IsNaN(g.X) || float.IsInfinity(g.X))
            {
                g.X = DefaultX;
            }
            if (float.IsNaN(g.Y) || float.IsInfinity(g.Y))
            {
                g.Y = DefaultY;
            }
            g.X = Mathf.Max(-(g.Width + extra - StripLeft), Mathf.Min(screenW - Strip, g.X));
            g.Y = Mathf.Max(0f, Mathf.Min(screenH - TitleH, g.Y));
            float total = Total(g);
            UiKit.Place(window, g.X, g.Y, total, g.Height);
            narrow = g.Width < 480f;
            Layout(refit);
        }

        private void Layout(bool refit)
        {
            BlueprintsWindowState g = Geo;
            float w = g.Width - 2f;
            float h = g.Height - TitleH - 4f;
            UiKit.Place(mainColumn, 0f, 0f, w, h);
            LayoutLayerBar(w);
            UiKit.Place(layerBar, 0f, 0f, w, layerBarHeight);
            float top = layerBarHeight + EditBarHeight;
            float drawH = Mathf.Max(40f, h - top - FootH);
            LayoutEditBar(w, layerBarHeight);
            UiKit.Place(viewport, 0f, top, w, drawH);
            UiKit.Place(footer, 0f, top + drawH, w, FootH);
            placeButton.gameObject.SetActive(!Editing);
            editButton.gameObject.SetActive(!Editing);
            float x = w - 6f;
            if (!Editing)
            {
                x -= PlaceButtonWidth();
                UiKit.Place((RectTransform)placeButton.transform, x, 3f, PlaceButtonWidth(), 24f);
                float editWidth = UiText.Width(editButton.Label) + 14f;
                x -= editWidth + 4f;
                UiKit.Place((RectTransform)editButton.transform, x, 4f, editWidth, 22f);
            }
            float[] widths = { 26f, 26f, 30f };
            for (int i = footerButtons.Length - 1; i >= 0; i--)
            {
                x -= widths[i] + 4f;
                UiKit.Place(footerButtons[i], x, 4f, widths[i], 22f);
            }
            UiKit.Place(hoverText.rectTransform, 8f, 0f, Mathf.Max(10f, x - 14f), FootH);
            sidePanel.gameObject.SetActive(g.SideBarOpen);
            if (g.SideBarOpen)
            {
                UiKit.Place(sidePanel, w, 0f, SideWidth, h);
                side.Layout(h);
            }
            sideHandleArrow.sprite = g.SideBarOpen ? UiGlyphs.ChevronRight : UiGlyphs.ChevronLeft;
            UiKit.Tip(sideHandle.gameObject, g.SideBarOpen ? T.HideSideBar : T.ShowSideBar);
            RefreshTitle();
            RefreshPlaceButton();
            if (refit)
            {
                Fit();
            }
            else
            {
                ApplyView();
            }
        }

        private float PlaceButtonWidth()
        {
            LocText label = placeButton.Label;
            return label != null ? Mathf.Max(64f, UiText.Width(label) + 20f) : 64f;
        }

        private void LayoutLayerBar(float width)
        {
            float x = 5f;
            float y = 4f;
            byte placed = BpHost.PlacedLayers(LibraryPath);
            for (int i = 0; i < layerButtons.Count; i++)
            {
                UiButton b = layerButtons[i];
                float bw;
                if (i == 0)
                {
                    bw = 36f;
                    b.On = AllSelected;
                    b.Dim = false;
                }
                else
                {
                    BlueprintLayer layer = layerOrder[i - 1];
                    bool on = !AllSelected && BlueprintLayers.Contains(Selection, layer);
                    b.On = on;
                    b.Dim = !AllSelected && !on;
                    b.Label.gameObject.SetActive(!narrow);
                    bw = narrow ? 28f : 4f + 17f + 5f + UiText.Width(b.Label) + 7f;
                    RectTransform icon = b.IconImage.rectTransform;
                    UiKit.Place(icon, narrow ? 5.5f : 4f, 3.5f, 17f, 17f);
                    UiKit.Stretch(b.Label.rectTransform, 26f, 0f, 4f, 0f);
                    layerTicks[i - 1].SetActive(BlueprintLayers.Contains(placed, layer));
                    SetLayerTooltip(b, layer, Analysis.CountByLayer()[(int)layer]);
                }
                if (x + bw > width - 5f && x > 5f)
                {
                    x = 5f;
                    y += 27f;
                }
                UiKit.Place((RectTransform)b.transform, x, y, bw, 24f);
                x += bw + 3f;
            }
            layerBarHeight = y + 24f + 5f;
        }

        private void CloseClicked()
        {
            if (MayDiscard())
            {
                BpHost.CloseViewer(true);
            }
        }

        public void Revalidate()
        {
            if (window != null)
            {
                Apply(false);
            }
        }

        public bool ContainsScreenPoint(Vector2 screen)
        {
            return !hidden && UiKit.Contains(window, screen);
        }

        private void Save()
        {
            try
            {
                POptions.WriteSettings(Options.Instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.SaveGeometry", e);
            }
        }

        private void BeginWindowDrag(string kind, PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            BlueprintsWindowState g = Geo;
            dragKind = kind;
            dragStart = RootPoint(e.position);
            gx = g.X;
            gy = g.Y;
            gw = g.Width;
            gh = g.Height;
        }

        private void WindowDrag(PointerEventData e)
        {
            if (dragKind == null)
            {
                return;
            }
            BlueprintsWindowState g = Geo;
            Vector2 p = RootPoint(e.position);
            float dx = p.x - dragStart.x;
            float dy = p.y - dragStart.y;
            if (dragKind == "move")
            {
                g.X = gx + dx;
                g.Y = gy + dy;
                Apply(false);
                return;
            }
            if (dragKind.Contains("e"))
            {
                g.Width = Mathf.Max(MinW, gw + dx);
            }
            if (dragKind.Contains("s"))
            {
                g.Height = Mathf.Max(MinH, gh + dy);
            }
            if (dragKind.Contains("w"))
            {
                float w = Mathf.Max(MinW, gw - dx);
                g.X = gx + gw - w;
                g.Width = w;
            }
            if (dragKind.Contains("n"))
            {
                float h = Mathf.Max(MinH, gh - dy);
                g.Y = gy + gh - h;
                g.Height = h;
            }
            Apply(true);
        }

        private void EndWindowDrag()
        {
            if (dragKind == null)
            {
                return;
            }
            if (dragKind == "move" && OnScreen())
            {
                Geo.Parked = false;
            }
            dragKind = null;
            Save();
        }

        private bool OnScreen()
        {
            BlueprintsWindowState g = Geo;
            return g.X >= 0f && g.Y >= 0f && g.X + Total(g) <= rootRt.rect.width && g.Y + g.Height <= rootRt.rect.height;
        }

        /// <summary>Double-click on the title: slide to the nearest edge, and back.</summary>
        private void ToggleParked()
        {
            BlueprintsWindowState g = Geo;
            float screenW = rootRt.rect.width;
            float screenH = rootRt.rect.height;
            if (g.Parked)
            {
                g.Parked = false;
                if (!float.IsNaN(g.UnparkedX) && !float.IsNaN(g.UnparkedY))
                {
                    g.X = g.UnparkedX;
                    g.Y = g.UnparkedY;
                }
            }
            else
            {
                float total = Total(g);
                g.Parked = true;
                g.UnparkedX = g.X;
                g.UnparkedY = g.Y;
                float toLeft = g.X;
                float toRight = screenW - (g.X + total);
                float toBottom = screenH - (g.Y + g.Height);
                float least = Mathf.Min(toLeft, Mathf.Min(toRight, toBottom));
                if (least == toBottom)
                {
                    g.Y = screenH;
                }
                else if (least == toLeft)
                {
                    g.X = -total;
                }
                else
                {
                    g.X = screenW;
                }
            }
            Apply(false);
            Save();
        }

        private Vector2 RootPoint(Vector2 screen)
        {
            Vector2 local = UiKit.Local(rootRt, screen);
            return new Vector2(local.x - rootRt.rect.xMin, -(local.y - rootRt.rect.yMax));
        }

        public void ToggleSideBar(bool? open = null)
        {
            BlueprintsWindowState g = Geo;
            g.SideBarOpen = open ?? !g.SideBarOpen;
            if (g.SideBarOpen)
            {
                // Widen into free room rather than shrink the drawing.
                float total = g.Width + SideWidth;
                if (g.X >= 0f && g.X + total > rootRt.rect.width)
                {
                    g.X = Mathf.Max(0f, rootRt.rect.width - total);
                }
                side.Rebuild();
            }
            Apply(false);
            Save();
        }

        public void SetTab(string tab)
        {
            Tab = tab;
            Geo.Tab = tab;
            side.Rebuild();
            RefreshTitle();
        }

        // ---- Title, place button -----------------------------------------------------------------------

        private void RefreshTitle()
        {
            int bad = Analysis.UnavailableCount(BlueprintLayers.All);
            bool show = bad > 0 && !(Geo.SideBarOpen && Tab == "details");
            warnBadge.gameObject.SetActive(show);
            if (show)
            {
                UiKit.SetText(warnText, string.Format(T.WarnBadgeFormat, bad));
                float w = UiText.Width(warnText) + 12f;
                warnBadge.anchorMin = warnBadge.anchorMax = new Vector2(1f, 0.5f);
                warnBadge.pivot = new Vector2(1f, 0.5f);
                warnBadge.anchoredPosition = new Vector2(-36f, 0f);
                warnBadge.sizeDelta = new Vector2(w, 16f);
                List<string> lines = new List<string>();
                foreach (AvailabilityLine line in Analysis.Availability)
                {
                    lines.Add(line.Text);
                }
                UiKit.Tip(warnBadge.gameObject, string.Format(T.WarnBadgeTooltipFormat, bad, string.Join("\n", lines.ToArray())));
            }
        }

        private void RefreshPlaceButton()
        {
            int count = 0;
            List<string> names = new List<string>();
            foreach (BlueprintLayer layer in BlueprintLayers.BuildOrder)
            {
                if (BlueprintLayers.Contains(Selection, layer) && BlueprintLayers.Contains(Present, layer))
                {
                    count++;
                    names.Add(BlueprintLayers.DisplayName(layer));
                }
            }
            if (AllSelected)
            {
                placeButton.SetLabel(T.Place);
                UiKit.Tip(placeButton.gameObject, T.PlaceAllTooltip);
            }
            else
            {
                placeButton.SetLabel(count == 1 ? T.PlaceOneLayer : string.Format(T.PlaceLayersFormat, count));
                UiKit.Tip(placeButton.gameObject, string.Format(T.PlaceOnlyFormat, string.Join(", ", names.ToArray())));
            }
        }

        // ---- Layer selection -----------------------------------------------------------

        private void SelectAll()
        {
            Selection = Present;
            Highlight.Clear();
            HighlightKey = null;
            LayersChanged();
        }

        public void ToggleLayer(BlueprintLayer layer)
        {
            byte bit = BlueprintLayers.Bit(layer);
            if (AllSelected)
            {
                Selection = bit;
            }
            else
            {
                Selection ^= bit;
                if (Selection == 0 || Selection == Present)
                {
                    Selection = Present;
                }
            }
            Highlight.Clear();
            HighlightKey = null;
            LayersChanged();
        }

        private void LayersChanged()
        {
            Layout(false);
            side.Rebuild();
            Redraw();
        }

        // ---- Drawing -----------------------------------------------------------------------------------

        public void Redraw()
        {
            if (drawingRenderer == null)
            {
                return;
            }
            drawingRenderer.Render(AllSelected ? BlueprintLayers.All : Selection, Highlight);
            image.texture = drawingRenderer.Texture;
            RectTransform rt = image.rectTransform;
            rt.sizeDelta = new Vector2(drawingRenderer.PixelWidth, drawingRenderer.PixelHeight);
            BuildLegend();
            ApplyView();
        }

        private void ApplyView()
        {
            if (drawingRenderer == null)
            {
                return;
            }
            RectTransform rt = image.rectTransform;
            float scale = cs / drawingRenderer.Ppc;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.localScale = new Vector3(scale, scale, 1f);
            rt.anchoredPosition = new Vector2(ox - BpRenderer.Margin * cs, -(oy - BpRenderer.Margin * cs));
            PlaceBox(selectBox, SelectedCell);
            PlaceBox(hoverBox, hoverCell);
            PlaceLabels();
        }

        private void PlaceBox(Image box, Vector2I? cell)
        {
            if (!cell.HasValue)
            {
                box.gameObject.SetActive(false);
                return;
            }
            box.gameObject.SetActive(true);
            Vector2I c = cell.Value;
            float x = ox + c.x * cs;
            float y = oy + (Blueprint.Height - 1 - c.y) * cs;
            UiKit.Place(box.rectTransform, x, y, cs, cs);
        }

        private void PlaceLabels()
        {
            int used = 0;
            foreach (BpRenderer.Label label in drawingRenderer.Labels)
            {
                if (label.IsPort && cs < 7f)
                {
                    continue;
                }
                if (used >= labelPool.Count)
                {
                    LocText text = UiKit.Text(labelHost, "Label", string.Empty, UiText.Body(11, UiPalette.Text, true), TextAlignmentOptions.Center);
                    RectTransform back = UiKit.Rect(text.rectTransform, "Back");
                    UiKit.Stretch(back, -1f, -1f, -1f, -1f);
                    UiKit.Image(back, BpColors.BoardOverlay, UiGlyphs.Rounded);
                    back.SetAsFirstSibling();
                    labelPool.Add(text);
                }
                LocText t = labelPool[used++];
                t.gameObject.SetActive(true);
                UiKit.SetText(t, label.Text);
                float tw = UiText.Width(t) + (label.IsPort ? 12f : 0f);
                float th = label.IsPort ? 18f : Mathf.Max(12f, cs * 0.8f);
                if (!label.IsPort)
                {
                    t.fontSize = Mathf.Clamp(cs * 0.6f, 9f, 22f);
                    t.transform.GetChild(0).gameObject.SetActive(false);
                    tw = th;
                }
                else
                {
                    t.fontSize = 11f;
                    t.transform.GetChild(0).gameObject.SetActive(true);
                    t.color = Color.white;
                }
                float px = ox + label.Cell.x * cs;
                float py = oy + (Blueprint.Height - label.Cell.y) * cs;
                float x = px - tw / 2f;
                float y = py - th / 2f;
                if (label.IsPort)
                {
                    switch (label.Side)
                    {
                        case PortSide.Left:
                            x = px - tw;
                            break;
                        case PortSide.Right:
                            x = px;
                            break;
                        case PortSide.Up:
                            y = py - th;
                            break;
                        default:
                            y = py;
                            break;
                    }
                }
                UiKit.Place(t.rectTransform, x, y, tw, th);
            }
            for (int i = used; i < labelPool.Count; i++)
            {
                labelPool[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Pipe contents legend at the drawing's bottom left (only with a pipe layer picked).</summary>
        private void BuildLegend()
        {
            UiKit.DestroyChildren(legend);
            if (drawingRenderer.Legend.Count == 0)
            {
                legend.gameObject.SetActive(false);
                return;
            }
            legend.gameObject.SetActive(true);
            UiKit.Image(UiKit.Fill(legend, "Back"), BpColors.LegendBack, UiGlyphs.Rounded);
            float x = 6f;
            foreach (KeyValuePair<string, Color> entry in drawingRenderer.Legend)
            {
                bool empty = entry.Key.Length == 0;
                Image dot = UiKit.Icon(legend, "Dot", empty ? UiGlyphs.Ring : UiGlyphs.Dot, empty ? BpColors.EmptyDot : entry.Value, x, 5f, 10f);
                dot.preserveAspect = true;
                LocText text = UiKit.Text(legend, "Name", empty ? T.EmptyWhenSaved : entry.Key, UiText.Body(11, BpColors.TextLight));
                float tw = UiText.Width(text);
                UiKit.Place(text.rectTransform, x + 14f, 0f, tw, 20f);
                x += 14f + tw + 10f;
            }
            legend.anchoredPosition = new Vector2(4f, 4f);
            legend.sizeDelta = new Vector2(x, 20f);
        }

        private float PortPad()
        {
            float pad = 0f;
            foreach (EdgePort port in Blueprint.Ports)
            {
                if (!string.IsNullOrEmpty(port.Label))
                {
                    pad = Mathf.Max(pad, port.Label.Length * 6.5f + 14f);
                }
            }
            return pad;
        }

        public void Fit()
        {
            float vw = viewport.rect.width;
            float vh = viewport.rect.height;
            if (vw < 2f || vh < 2f || Blueprint.Width <= 0 || Blueprint.Height <= 0)
            {
                ApplyView();
                return;
            }
            float pp = PortPad();
            float padX = 12f + (pp > 0f ? pp + 36f : 0f);
            float padY = 22f;
            cs = Mathf.Min(64f, Mathf.Max(1f, Mathf.Min((vw - 2f * padX) / Blueprint.Width, (vh - 2f * padY) / Blueprint.Height)));
            ox = (vw - Blueprint.Width * cs) / 2f;
            oy = (vh - Blueprint.Height * cs) / 2f;
            ApplyView();
        }

        private void Zoom(float factor, Vector2? about)
        {
            Vector2 p = about ?? new Vector2(viewport.rect.width / 2f, viewport.rect.height / 2f);
            float n = Mathf.Clamp(cs * factor, MinCell, MaxCell);
            float k = n / cs;
            ox = p.x - (p.x - ox) * k;
            oy = p.y - (p.y - oy) * k;
            cs = n;
            ApplyView();
        }

        /// <summary>Viewport-local point, x right and y down from its top-left.</summary>
        private Vector2 ViewLocal(Vector2 screen)
        {
            Vector2 local = UiKit.Local(viewport, screen);
            Rect r = viewport.rect;
            return new Vector2(local.x - r.xMin, r.yMax - local.y);
        }

        /// <summary>The cell at a screen point, also beyond the blueprint's edges.</summary>
        private Vector2I RawCellAt(Vector2 screen)
        {
            Vector2 p = ViewLocal(screen);
            return new Vector2I(Mathf.FloorToInt((p.x - ox) / cs), Blueprint.Height - 1 - Mathf.FloorToInt((p.y - oy) / cs));
        }

        private Vector2I? CellAt(Vector2 screen)
        {
            Vector2I cell = RawCellAt(screen);
            if (cell.x < 0 || cell.y < 0 || cell.x >= Blueprint.Width || cell.y >= Blueprint.Height)
            {
                return null;
            }
            return cell;
        }

        private void BeginPan(PointerEventData e)
        {
            if (Editing && e.button == PointerEventData.InputButton.Left)
            {
                BeginRemove(e);
                return;
            }
            // While a drag removes parts, the other mouse buttons move the drawing.
            if (e.button != PointerEventData.InputButton.Left && !Editing)
            {
                return;
            }
            panning = true;
            panStart = ViewLocal(e.position);
            panOrigin = new Vector2(ox, oy);
        }

        private void Pan(PointerEventData e)
        {
            if (removing)
            {
                DragRemove(e);
                return;
            }
            if (!panning)
            {
                return;
            }
            Vector2 p = ViewLocal(e.position);
            ox = panOrigin.x + (p.x - panStart.x);
            oy = panOrigin.y + (p.y - panStart.y);
            ApplyView();
        }

        private void DrawingClicked(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || e.dragging)
            {
                return;
            }
            Vector2I? cell = CellAt(e.position);
            if (Editing)
            {
                if (cell.HasValue)
                {
                    RemoveParts(new HashSet<int>(VisiblePartsAt(cell.Value)));
                }
                return;
            }
            if (!cell.HasValue || VisiblePartsAt(cell.Value).Count == 0)
            {
                if (SelectedCell.HasValue)
                {
                    SelectedCell = null;
                    side.Rebuild();
                    ApplyView();
                }
                return;
            }
            SelectedCell = cell;
            Tab = "details";
            if (!Geo.SideBarOpen)
            {
                ToggleSideBar(true);
            }
            else
            {
                side.Rebuild();
                RefreshTitle();
            }
            ApplyView();
        }

        public bool ClearSelectedPart()
        {
            if (!SelectedCell.HasValue)
            {
                return false;
            }
            SelectedCell = null;
            side.Rebuild();
            ApplyView();
            return true;
        }

        private static readonly BlueprintLayer[] HoverOrder =
        {
            BlueprintLayer.Automation, BlueprintLayer.PowerWires, BlueprintLayer.ConveyorRails, BlueprintLayer.GasPipes,
            BlueprintLayer.LiquidPipes, BlueprintLayer.Buildings, BlueprintLayer.Tiles, BlueprintLayer.Background,
        };

        /// <summary>The parts at a cell in the selected layers, top layer first (as the hover line and card show them).</summary>
        public List<int> VisiblePartsAt(Vector2I cell)
        {
            List<int> result = new List<int>();
            IReadOnlyList<int> at = Analysis.PartsAt(cell.x, cell.y);
            foreach (BlueprintLayer layer in HoverOrder)
            {
                if (!AllSelected && !BlueprintLayers.Contains(Selection, layer))
                {
                    continue;
                }
                foreach (int index in at)
                {
                    if (Analysis.Parts[index].Layer == layer)
                    {
                        result.Add(index);
                    }
                }
            }
            return result;
        }

        private IEnumerator HoverTick()
        {
            while (viewport != null && !hidden)
            {
                Vector2 mouse = KInputManager.GetMousePos();
                if (!UiKit.Contains(viewport, mouse) || BpHost.MenuOpen || BpHost.DialogOpen)
                {
                    SetHover(null);
                    break;
                }
                if (!panning && !removing)
                {
                    SetHover(CellAt(mouse));
                }
                if (Editing && Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
                {
                    UndoEdit();
                }
                yield return null;
            }
            hoverTick = null;
        }

        private void SetHover(Vector2I? cell)
        {
            if (Nullable.Equals(cell, hoverCell))
            {
                return;
            }
            hoverCell = cell;
            PlaceBox(hoverBox, hoverCell);
            UiKit.SetText(hoverText, BpViewerSide.HoverLine(this, cell));
        }

        // ---- Placing ------------------------------------------------------------------------------------

        public void PlaceClicked()
        {
            BpHost.Guard("Place", () =>
            {
                BpPlaceOptions o = BpHost.PlaceOptions;
                byte mask = AllSelected ? Present : Selection;
                MirrorReport mirror = Analysis.MirrorCheck(mask);
                PlacementRequest request = new PlacementRequest
                {
                    Blueprint = Blueprint,
                    Layers = mask,
                    Materials = Materials,
                    Mirror = o.Mirror && mirror.Feasible,
                    ApplySettings = o.ApplySettings,
                    DigOpenSpace = o.DigOpenSpace,
                    OutlineOnly = o.OutlineOnly,
                    KeepPlacing = o.KeepPlacing,
                };
                BpHost.BeginPlacement(request, AllSelected);
            });
        }

        /// <summary>The window hides while a subset of layers is placed (and while all layers are, until it closes).</summary>
        public void SetHiddenForPlacement(bool hide)
        {
            hidden = hide;
            window.gameObject.SetActive(!hide);
            if (!hide)
            {
                Apply(false);
            }
        }

        /// <summary>After one partial placement the selection moves on to the layers not placed yet and the
        /// side bar shows the Place tab, where the result line and "Undo last placement" are (the no-toasts rule). A
        /// closed side bar stays closed: the window never resizes by
        /// itself, and the layer ticks still show what was placed.</summary>
        public void AfterPartialPlacement(bool madeOrders)
        {
            byte placed = BpHost.PlacedLayers(LibraryPath);
            byte rest = (byte)(Present & ~placed);
            Selection = rest != 0 && rest != Present ? rest : Present;
            Highlight.Clear();
            HighlightKey = null;
            PlaceError = null;
            if (madeOrders)
            {
                Tab = "place";
                Geo.Tab = "place";
            }
            LayersChanged();
            RefreshTitle();
        }

        /// <summary>Placing could not start: the reason goes at the top of the Place tab.</summary>
        public void ShowPlaceError(string message)
        {
            PlaceError = message;
            SetTab("place");
        }

        /// <summary>Opened from the game's notification about left-out parts: Place tab with the side bar open (the
        /// window is new, so opening the side bar moves nothing the player was looking at).</summary>
        public void ShowPlaceResult()
        {
            if (!Geo.SideBarOpen)
            {
                ToggleSideBar(true);
            }
            ReasonsOpen = true;
            SetTab("place");
        }

        public void PlacementChanged()
        {
            if (!hidden)
            {
                Layout(false);
                side.Rebuild();
            }
        }

        public void SetHighlight(List<int> parts, string key)
        {
            Highlight.Clear();
            if (parts != null)
            {
                Highlight.AddRange(parts);
            }
            HighlightKey = key;
            Redraw();
        }
    }
}
