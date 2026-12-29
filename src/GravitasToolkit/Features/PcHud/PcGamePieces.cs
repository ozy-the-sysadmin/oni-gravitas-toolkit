using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Where the game's own pieces stand among our blocks. The game lays them out around its own, smaller bars:
    /// - Its bottom-right stack ("BottomPanelRight": the details panel with its side screen, over the tool menu with the
    ///   sandbox tools' settings and the tool filter) is raised as a whole, so what the game stacks over its hidden rows
    ///   of tools stands over ours. The game's own spacing and order stay.
    /// - The All Resources and All Diagnostics windows, the debug tools and the sandbox tools' settings keep left of the
    ///   right column; diagnostics, which the time panel opens, of the selection card too.
    /// - Its windows with a title (another mod's management screen, All Resources, All Diagnostics, the
    ///   debug tools) move by it like ours and stay where the player put them.
    /// Nothing is resized or restyled, and everything goes back when the interface goes.
    /// </summary>
    internal sealed class PcGamePieces : PcPart
    {
        private struct Origin
        {
            public Vector2 Position;
            public Vector3 Scale;
        }

        /// <summary>Over our layer, which is part of the game's overlay canvas (0), and under its management screens (10).</summary>
        private const int OverPanels = 1;

        /// <summary>Where the game's windows have their title.</summary>
        private static readonly string[] titles = { "Title", "TitleBar", "Header", "Screen/Bar", "Showhide Row", "TitleLabel" };

        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>The game's windows shown so far; null: one without a title.</summary>
        private static readonly Dictionary<Component, WindowMove> windows = new Dictionary<Component, WindowMove>();

        private readonly Dictionary<RectTransform, Origin> moved = new Dictionary<RectTransform, Origin>();
        private RectTransform stack;
        private RectTransform debug;

        public override string Name => "GamePieces";

        public override void Build(RectTransform root)
        {
            Transform canvas = GameScreenManager.Instance.ssOverlayCanvas.transform;
            stack = canvas.Find("BottomPanelRight") as RectTransform;
            debug = canvas.Find("Debug") as RectTransform;
        }

        public override void Tick()
        {
            RectTransform root = PcHudLayer.Root;
            if (root == null)
            {
                return;
            }
            RaiseStack(root);
            List(root, AllResourcesScreen.Instance, PcLayout.ColumnLeft);
            List(root, AllDiagnosticsScreen.Instance, PcSelection.DockLeft);
            KeepLeftOfColumn(root, debug);
            Movable(DebugPaintElementScreen.Instance);
            Movable(DebugBaseTemplateButton.Instance);
            Managed();
            KeepLeftOfColumn(root, SandboxToolParameterMenu.instance);
        }

        /// <summary>The management screen the game shows itself, unless it fills the screen.</summary>
        private void Managed()
        {
            ManagementMenu.ScreenData active = ManagementMenu.Instance != null ? ManagementMenu.Instance.activeScreen : null;
            KScreen screen = active?.screen;
            if (screen != null && !windows.ContainsKey(screen) && !PcWindows.Replaces(screen)
                && screen.transform.IsChildOf(GameScreenManager.Instance.ssOverlayCanvas.transform) && screen.GetComponentInChildren<WindowMove>(true) == null)
            {
                Movable(screen);
            }
        }

        /// <summary>One of the game's two lists: left of <paramref name="left"/> until the player moves it, then over our panels.</summary>
        private void List(RectTransform root, KScreen list, float left)
        {
            if (list == null)
            {
                return;
            }
            // Closed, it is only transparent: a place the player gave it holds all the same.
            WindowMove move = windows.TryGetValue(list, out WindowMove known) ? known : list.IsScreenActive() ? Movable(list) : null;
            bool moved = move != null && move.Moved;
            if (!moved)
            {
                KeepLeftOf(root, list, left);
            }
            if (move != null && list.TryGetComponent(out Canvas own))
            {
                Raise(own, moved && !PcLayout.WindowOpen);
            }
        }

        private static void Raise(Canvas canvas, bool over)
        {
            if (canvas.overrideSorting != over)
            {
                canvas.overrideSorting = over;
                canvas.sortingOrder = over ? OverPanels : 0;
            }
        }

        private WindowMove Movable(Component window)
        {
            if (window == null || !window.gameObject.activeInHierarchy)
            {
                return null;
            }
            if (!windows.TryGetValue(window, out WindowMove move))
            {
                RectTransform rt = (RectTransform)window.transform;
                Remember(rt);
                Transform title = TitleOf(rt);
                move = title != null ? WindowMove.On(title.gameObject, rt, window.GetType().Name) : null;
                windows.Add(window, move);
            }
            return move;
        }

        private static Transform TitleOf(Transform window)
        {
            foreach (string name in titles)
            {
                if (window.Find(name) is Transform title)
                {
                    return title;
                }
            }
            return null;
        }

        /// <summary>This screen of the game's stands over the resources column, as it does until the player moves it away.</summary>
        public static bool OverColumn(KScreen screen)
        {
            if (screen == null || !windows.TryGetValue(screen, out WindowMove move) || move == null || !move.Moved)
            {
                return true;
            }
            RectTransform root = PcHudLayer.Root;
            ((RectTransform)screen.transform).GetWorldCorners(corners);
            return root.InverseTransformPoint(corners[0]).x - root.rect.xMin < PcLayout.Right
                && root.InverseTransformPoint(corners[2]).x - root.rect.xMin > PcLayout.ColumnLeft;
        }

        private void RaiseStack(RectTransform root)
        {
            ToolMenu menu = ToolMenu.Instance;
            if (stack == null || menu == null || !menu.transform.IsChildOf(stack))
            {
                PcLayout.DetailsTop = PcLayout.Height;
                return;
            }
            Vector3 scale = Remember(stack).Scale * PcLayout.GameShrink;
            if (stack.localScale != scale)
            {
                stack.localScale = scale;
            }
            if (menu.gameObject.activeInHierarchy)
            {
                float top = root.InverseTransformPoint(menu.transform.TransformPoint(0f, HiddenTop(menu.transform), 0f)).y;
                float shift = root.rect.yMax - PcLayout.RightStackTop - top;
                if (Mathf.Abs(shift) > 0.5f)
                {
                    stack.position += root.TransformVector(0f, shift, 0f);
                }
            }
            else if (stack.anchoredPosition != Remember(stack).Position)
            {
                // On the starmap the game puts its tools away: nothing of ours stands there to clear.
                stack.anchoredPosition = Remember(stack).Position;
            }
            DetailsScreen details = DetailsScreen.Instance;
            if (details != null && details.gameObject.activeInHierarchy && details.transform.localScale != Vector3.zero)
            {
                ((RectTransform)details.transform).GetWorldCorners(corners);
                PcLayout.DetailsTop = root.rect.yMax - root.InverseTransformPoint(corners[1]).y;
            }
            else
            {
                PcLayout.DetailsTop = PcSelection.DockTop;
            }
        }

        /// <summary>
        /// Top of the tool menu's pieces that ours replace, in the menu's space. Shrunk to nothing, they still take their
        /// room in its layout, so the game's next piece starts just above.
        /// </summary>
        private static float HiddenTop(Transform menu)
        {
            float top = ((RectTransform)menu).rect.yMin;
            for (int i = 0; i < menu.childCount; i++)
            {
                if (menu.GetChild(i) is RectTransform child && child.gameObject.activeSelf && child.localScale == Vector3.zero
                    && !(child.TryGetComponent(out LayoutElement element) && element.ignoreLayout))
                {
                    top = Mathf.Max(top, child.localPosition.y + child.rect.yMax);
                }
            }
            return top;
        }

        private void KeepLeftOfColumn(RectTransform root, Component piece) => KeepLeftOf(root, piece, PcLayout.ColumnLeft);

        private void KeepLeftOf(RectTransform root, Component piece, float left)
        {
            if (piece == null || !piece.gameObject.activeInHierarchy || !(piece.transform is RectTransform rt))
            {
                return;
            }
            Remember(rt);
            rt.GetWorldCorners(corners);
            float shift = root.rect.xMin + left - PcLayout.Gap - root.InverseTransformPoint(corners[2]).x;
            // Under the overlays' row.
            float down = Mathf.Min(0f, root.rect.yMax - PcColumn.Top - root.InverseTransformPoint(corners[2]).y);
            if (Mathf.Abs(shift) > 0.5f || down < -0.5f)
            {
                rt.position += root.TransformVector(shift, down, 0f);
            }
        }

        private Origin Remember(RectTransform rt)
        {
            if (!moved.TryGetValue(rt, out Origin origin))
            {
                origin = new Origin { Position = rt.anchoredPosition, Scale = rt.localScale };
                moved.Add(rt, origin);
            }
            return origin;
        }

        public override void Forget()
        {
            foreach (KeyValuePair<Component, WindowMove> window in windows)
            {
                if (window.Value != null)
                {
                    window.Value.Release();
                }
            }
            windows.Clear();
            foreach (KScreen list in new KScreen[] { AllResourcesScreen.Instance, AllDiagnosticsScreen.Instance })
            {
                if (list != null && list.TryGetComponent(out Canvas own))
                {
                    Raise(own, false);
                }
            }
            foreach (KeyValuePair<RectTransform, Origin> piece in moved)
            {
                if (piece.Key != null)
                {
                    piece.Key.anchoredPosition = piece.Value.Position;
                    piece.Key.localScale = piece.Value.Scale;
                }
            }
            moved.Clear();
            stack = debug = null;
            PcLayout.DetailsTop = PcLayout.Height;
        }
    }
}
