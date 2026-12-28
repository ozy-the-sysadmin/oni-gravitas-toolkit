using System.Collections.Generic;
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
    /// Nothing is resized or restyled, and everything goes back when the interface goes.
    /// </summary>
    internal sealed class PcGamePieces : PcPart
    {
        private struct Origin
        {
            public Vector2 Position;
            public Vector3 Scale;
        }

        private static readonly Vector3[] corners = new Vector3[4];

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
            KeepLeftOfColumn(root, AllResourcesScreen.Instance);
            RectTransform card = PcSelection.Card;
            KeepLeftOf(root, AllDiagnosticsScreen.Instance, card != null ? Mathf.Min(PcLayout.ColumnLeft, card.anchoredPosition.x) : PcLayout.ColumnLeft);
            KeepLeftOfColumn(root, debug);
            KeepLeftOfColumn(root, SandboxToolParameterMenu.instance);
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
                PcLayout.DetailsTop = PcLayout.Height;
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
            if (Mathf.Abs(shift) > 0.5f)
            {
                rt.position += root.TransformVector(shift, 0f, 0f);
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
