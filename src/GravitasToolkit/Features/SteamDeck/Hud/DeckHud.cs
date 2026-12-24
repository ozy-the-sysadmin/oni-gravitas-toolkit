using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The compact colony interface on a Steam Deck: one bar across the top (<see cref="DeckTopBar"/>), three buttons in
    /// the bottom corners (<see cref="DeckTiles"/>) and the asteroid's column on the right (<see cref="DeckColumn"/>).
    /// The game's own rows it replaces are shrunk to nothing, never deactivated, so their logic keeps running (the speed
    /// buttons, the management menu, the tool parameters); the game's meter row is moved into the bar, so the meters other
    /// mods add come along. Everything goes back as it was when the option or the feature is turned off.
    /// </summary>
    internal static class DeckHud
    {
        private const string BackName = "GravitasToolkitDeckHudBack";
        private const string RootName = "GravitasToolkitDeckHud";
        private const float CheckSeconds = 0.5f;

        private static RectTransform canvas;
        private static RectTransform back;
        private static RectTransform root;
        private static bool failed;
        private static float nextCheck;

        /// <summary>The game objects shrunk to nothing, with the scale they had.</summary>
        private static readonly Dictionary<Transform, Vector3> hidden = new Dictionary<Transform, Vector3>();

        private static RectTransform movedPanel;
        private static Vector2 movedAnchorMin, movedAnchorMax, movedPivot, movedPosition;
        private static Vector3 movedScale = Vector3.one;
        private static LayoutElement addedIgnore;

        /// <summary>The compact interface is up.</summary>
        public static bool Shown => root != null;

        /// <summary>Behind the game's meter row: the bar's strip and plates.</summary>
        internal static RectTransform Back => back;

        /// <summary>Above the game's interface: everything else.</summary>
        internal static RectTransform Root => root;

        /// <summary>The overlay canvas's size, in its own units (the space every part is laid out in).</summary>
        internal static Vector2 Size => root != null ? root.rect.size : new Vector2(1280f, 800f);

        /// <summary>
        /// The game's interface scale in force: the layers undo it, so the compact interface keeps its size whatever the
        /// player sets (it is sized for the Deck's screen; the game's own windows still follow the setting).
        /// </summary>
        private static float userScale = 1f;
        private static Vector2 fittedFor;

        private static bool Wanted
        {
            get
            {
                return SteamDeck.Serves && Options.Instance.SteamDeckHud && !Blueprints.BpEditRoom.IsOpen && Game.Instance != null && Game.Instance.GameStarted()
                    && GameScreenManager.Instance != null && GameScreenManager.Instance.ssOverlayCanvas != null
                    && TopLeftControlScreen.Instance != null;
            }
        }

        public static void Tick()
        {
            bool wanted = !failed && Wanted;
            if (wanted != Shown)
            {
                if (wanted)
                {
                    Build();
                }
                else
                {
                    Forget();
                }
            }
            if (!Shown)
            {
                return;
            }
            try
            {
                if (Time.unscaledTime >= nextCheck)
                {
                    nextCheck = Time.unscaledTime + CheckSeconds;
                    HideGameParts();
                    Fit();
                    PlaceMeterRow();
                }
                DeckTopBar.Tick();
                DeckTiles.Tick();
                DeckColumn.Tick();
                DeckPlacing.Tick();
                DeckMaterialCard.Tick();
            }
            catch (Exception e)
            {
                failed = true;
                Log.WarnOnce("SteamDeck.HudTick", e);
                Forget();
            }
        }

        private static void Build()
        {
            try
            {
                // The PC interface gives the game's pieces back first, so the scales recorded here are the game's own.
                GravitasToolkit.Features.PcHud.PcHudLayer.Forget();
                canvas = (RectTransform)GameScreenManager.Instance.ssOverlayCanvas.transform;
                back = Layer(BackName, BackIndex());
                root = Layer(RootName, FrontIndex());
                fittedFor = Vector2.zero;
                Fit();
                HideGameParts();
                DeckTopBar.Build(back, root);
                DeckTiles.Build(root);
                DeckColumn.Build(root);
                PlaceMeterRow();
                nextCheck = Time.unscaledTime + CheckSeconds;
            }
            catch (Exception e)
            {
                failed = true;
                Log.WarnOnce("SteamDeck.HudBuild", e);
                Forget();
            }
        }

        private static RectTransform Layer(string name, int index)
        {
            RectTransform rt = UiKit.Rect(canvas, name);
            rt.gameObject.layer = canvas.gameObject.layer;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.SetSiblingIndex(Mathf.Clamp(index, 0, canvas.childCount - 1));
            return rt;
        }

        /// <summary>Sizes both layers to the canvas at the game's 100 % interface scale (again when the scale or the screen changes).</summary>
        private static void Fit()
        {
            KCanvasScaler scaler = canvas.GetComponentInParent<KCanvasScaler>();
            float scale = scaler != null && scaler.GetUserScale() > 0.1f ? scaler.GetUserScale() : 1f;
            Vector2 size = canvas.rect.size;
            if (Mathf.Approximately(scale, userScale) && size == fittedFor)
            {
                return;
            }
            userScale = scale;
            fittedFor = size;
            foreach (RectTransform layer in new[] { back, root })
            {
                layer.sizeDelta = size * scale;
                layer.localScale = Vector3.one / scale;
            }
            if (movedPanel != null)
            {
                movedPanel.localScale = movedScale / scale;
            }
        }

        /// <summary>Sizes a layer of its own (a wheel) as the compact interface's: centred, the interface scale undone.</summary>
        internal static void FitLayer(RectTransform layer)
        {
            RectTransform parent = (RectTransform)layer.parent;
            KCanvasScaler scaler = parent.GetComponentInParent<KCanvasScaler>();
            float scale = scaler != null && scaler.GetUserScale() > 0.1f ? scaler.GetUserScale() : 1f;
            layer.anchorMin = layer.anchorMax = layer.pivot = new Vector2(0.5f, 0.5f);
            layer.anchoredPosition = Vector2.zero;
            layer.sizeDelta = parent.rect.size * scale;
            layer.localScale = Vector3.one / scale;
        }

        /// <summary>Just behind the game's top-left panel (the meter row is drawn over the bar).</summary>
        private static int BackIndex()
        {
            Transform left = TopLeftControlScreen.Instance.transform;
            while (left.parent != null && left.parent != canvas)
            {
                left = left.parent;
            }
            return left.parent == canvas ? left.GetSiblingIndex() : 0;
        }

        /// <summary>Just under the pause menu's layer (the game's screens and dialogs above it stay above).</summary>
        private static int FrontIndex()
        {
            Transform front = canvas.Find("MiddleCenter - InFrontOfEverything");
            return front != null ? front.GetSiblingIndex() : canvas.childCount - 1;
        }

        /// <summary>Shrinks the game's parts the compact interface replaces (again: the game rebuilds some of them).</summary>
        private static void HideGameParts()
        {
            Hide(NotificationScreen.Instance);
            Hide(OverlayMenu.Instance != null ? OverlayMenu.Instance.transform : null);
            Hide(WorldSelector.Instance);
            Hide(ColonyDiagnosticScreen.Instance);
            Hide(PinnedResourcesPanel.Instance);
            Hide(canvas.Find("BuildWatermark"));
            Hide(ManagementMenu.Instance);
            Hide(PlanScreen.Instance);
            // The game's Copy button beside the build menu: L4 copies, and the Build button shows the last building.
            Hide(PlanScreen.Instance != null && PlanScreen.Instance.copyBuildingButton != null ? PlanScreen.Instance.copyBuildingButton.transform : null);
            // The building grid and its material panel sit beside the plan screen: the Build wheel and the material card replace them.
            Hide(PlanScreen.Instance != null && PlanScreen.Instance.ProductInfoScreen != null ? PlanScreen.Instance.ProductInfoScreen.transform.parent : null);
            TopLeftControlScreen top = TopLeftControlScreen.Instance;
            Hide(top.secondaryRow);
            Hide(top.transform.Find("BaseName"));
            Transform left = top.transform.parent;
            if (left != null)
            {
                foreach (Transform child in left)
                {
                    if (child.name.StartsWith("AsteroidClockPanel", StringComparison.Ordinal))
                    {
                        Hide(child);
                    }
                }
            }
            if (ToolMenu.Instance != null)
            {
                foreach (Transform child in ToolMenu.Instance.transform)
                {
                    if (child.name == "prefabToolRow")
                    {
                        Hide(child);
                    }
                }
            }
        }

        private static void Hide(Component part)
        {
            if (part == null)
            {
                return;
            }
            Transform t = part.transform;
            if (!hidden.ContainsKey(t))
            {
                hidden[t] = t.localScale;
            }
            t.localScale = Vector3.zero;
        }

        /// <summary>Moves the game's top-left panel so its meter row sits in the bar, after the time plate.</summary>
        private static void PlaceMeterRow()
        {
            RectTransform panel = TopLeftControlScreen.Instance.transform as RectTransform;
            if (panel == null)
            {
                return;
            }
            if (movedPanel != panel)
            {
                RestorePanel();
                movedPanel = panel;
                movedAnchorMin = panel.anchorMin;
                movedAnchorMax = panel.anchorMax;
                movedPivot = panel.pivot;
                movedPosition = panel.anchoredPosition;
                movedScale = panel.localScale;
                // The meter row keeps the size it has at 100 %, as the bar around it does.
                panel.localScale = movedScale / userScale;
                if (!panel.TryGetComponent(out LayoutElement element))
                {
                    element = addedIgnore = panel.gameObject.AddComponent<LayoutElement>();
                }
                element.ignoreLayout = true;
            }
            RectTransform row = panel.Find("StatusDisplay") as RectTransform;
            if (row == null || !MetersBounds(row, out Rect meters))
            {
                return;
            }
            Unwrap(row);
            // The meters' top-left corner goes to the meters plate, centred in the bar's height (the bar's space, y up).
            Vector2 target = new Vector2(back.rect.xMin + DeckTopBar.MetersLeft + DeckTopBar.PlatePad,
                back.rect.yMax - (DeckTopBar.Height - meters.height) / 2f);
            Vector2 shift = target - new Vector2(meters.xMin, meters.yMax);
            if (shift.sqrMagnitude > 0.25f)
            {
                panel.position += back.TransformVector(shift);
                MetersBounds(row, out meters);
            }
            DeckTopBar.MetersRight(meters.xMax - back.rect.xMin);
        }

        private static readonly Vector3[] corners = new Vector3[4];
        private static readonly List<LocText> unwrapped = new List<LocText>();
        private static int unwrappedCount = -1;

        /// <summary>
        /// The meters' values on one line: the game wraps them at the Deck's size ("21/" over "21"); the bar has the
        /// width. Done again when a meter comes or goes; given back with the rest.
        /// </summary>
        private static void Unwrap(RectTransform row)
        {
            int count = row.childCount;
            foreach (Transform child in row)
            {
                count += child.childCount;
            }
            if (count == unwrappedCount)
            {
                return;
            }
            unwrappedCount = count;
            foreach (LocText text in row.GetComponentsInChildren<LocText>(true))
            {
                if (text.textWrappingMode != TMPro.TextWrappingModes.NoWrap && !unwrapped.Contains(text))
                {
                    text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    unwrapped.Add(text);
                }
            }
            HideGraphs(row);
        }

        private static readonly List<LayoutElement> ignoredGraphs = new List<LayoutElement>();
        private static readonly List<LayoutElement> addedGraphElements = new List<LayoutElement>();

        /// <summary>
        /// The small graphs beside the meters' values (stress, calories) are shrunk and leave the row's layout, so the
        /// values close up. Shrunk, not switched off: the game still colours them.
        /// </summary>
        private static void HideGraphs(RectTransform row)
        {
            foreach (MeterScreen_ValueTrackerDisplayer meter in row.GetComponentsInChildren<MeterScreen_ValueTrackerDisplayer>(true))
            {
                GameObject graph = meter.diagnosticGraph;
                if (graph == null || hidden.ContainsKey(graph.transform))
                {
                    continue;
                }
                Hide(graph.transform);
                if (!graph.TryGetComponent(out LayoutElement element))
                {
                    element = graph.AddComponent<LayoutElement>();
                    addedGraphElements.Add(element);
                }
                else if (!element.ignoreLayout)
                {
                    ignoredGraphs.Add(element);
                }
                element.ignoreLayout = true;
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)meter.transform);
            }
        }

        private static void ShowGraphs()
        {
            foreach (LayoutElement element in addedGraphElements)
            {
                if (element != null)
                {
                    UnityEngine.Object.Destroy(element);
                }
            }
            foreach (LayoutElement element in ignoredGraphs)
            {
                if (element != null)
                {
                    element.ignoreLayout = false;
                }
            }
            addedGraphElements.Clear();
            ignoredGraphs.Clear();
        }

        private static void Rewrap()
        {
            foreach (LocText text in unwrapped)
            {
                if (text != null)
                {
                    text.textWrappingMode = TMPro.TextWrappingModes.Normal;
                }
            }
            unwrapped.Clear();
            unwrappedCount = -1;
        }

        /// <summary>The visible meters of the game's row (its own rect is taller than they are), in the bar's space.</summary>
        private static bool MetersBounds(RectTransform row, out Rect bounds)
        {
            bounds = default;
            bool any = false;
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (Transform child in row)
            {
                if (!child.gameObject.activeInHierarchy || !(child is RectTransform rt) || rt.rect.width <= 0f || child.localScale.x <= 0f)
                {
                    continue;
                }
                rt.GetWorldCorners(corners);
                Vector3 a = back.InverseTransformPoint(corners[0]);
                Vector3 b = back.InverseTransformPoint(corners[2]);
                xMin = Mathf.Min(xMin, a.x);
                yMin = Mathf.Min(yMin, a.y);
                xMax = Mathf.Max(xMax, b.x);
                yMax = Mathf.Max(yMax, b.y);
                any = true;
            }
            if (any)
            {
                bounds = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
            return any;
        }

        private static void RestorePanel()
        {
            if (movedPanel != null)
            {
                movedPanel.anchorMin = movedAnchorMin;
                movedPanel.anchorMax = movedAnchorMax;
                movedPanel.pivot = movedPivot;
                movedPanel.anchoredPosition = movedPosition;
                movedPanel.localScale = movedScale;
                if (addedIgnore != null)
                {
                    UnityEngine.Object.Destroy(addedIgnore);
                }
                else if (movedPanel.TryGetComponent(out LayoutElement element))
                {
                    element.ignoreLayout = false;
                }
            }
            movedPanel = null;
            addedIgnore = null;
        }

        /// <summary>Gives back everything the game had and drops the interface (option off, colony left).</summary>
        public static void Forget()
        {
            foreach (KeyValuePair<Transform, Vector3> part in hidden)
            {
                if (part.Key != null)
                {
                    part.Key.localScale = part.Value;
                }
            }
            hidden.Clear();
            ShowGraphs();
            Rewrap();
            RestorePanel();
            DeckTopBar.Forget();
            DeckTiles.Forget();
            DeckColumn.Forget();
            DeckPlacing.Forget();
            DeckMaterialCard.Forget();
            DeckFocus.Forget();
            if (back != null)
            {
                UnityEngine.Object.Destroy(back.gameObject);
            }
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }
            back = root = canvas = null;
        }

        /// <summary>Leaving the colony: everything above is gone with it; a failure is tried again in the next one.</summary>
        public static void OnSceneLeft()
        {
            Forget();
            failed = false;
        }

        // ---- What the player has in hand, shared by the parts ----

        /// <summary>A building is in hand (placing it, or drawing a line of it).</summary>
        public static bool BuildingInHand
        {
            get
            {
                InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
                return tool is BuildTool || tool is PrebuildTool || tool is BaseUtilityBuildTool;
            }
        }

        /// <summary>The building in hand, or null.</summary>
        public static BuildingDef DefInHand
        {
            get
            {
                ProductInfoScreen info = PlanScreen.Instance != null ? PlanScreen.Instance.ProductInfoScreen : null;
                return BuildingInHand && info != null ? info.currentDef : null;
            }
        }

        /// <summary>A tool other than selection and building is in hand (dig, cancel, priority...).</summary>
        public static InterfaceTool ToolInHand
        {
            get
            {
                InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
                return tool == null || tool is SelectTool || BuildingInHand ? null : tool;
            }
        }

        /// <summary>One of the game's management screens is open (Vitals, Research...).</summary>
        public static bool ScreenOpen => ManagementMenu.Instance != null && ManagementMenu.Instance.activeScreen != null;

        /// <summary>Something is selected (its details are open).</summary>
        public static bool Selected => SelectTool.Instance != null && SelectTool.Instance.selected != null;
    }
}
