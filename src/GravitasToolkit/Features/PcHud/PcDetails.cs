using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The game's details panel of the selected object stands above the tools block instead of under it. Its side screen
    /// (options, errands) hangs from its bottom-left corner, so it follows. The panel stays the game's own: only its height
    /// on the screen changes, and it goes back when the interface goes.
    /// </summary>
    internal sealed class PcDetails : PcPart
    {
        private static readonly Vector3[] corners = new Vector3[4];

        private RectTransform moved;
        private Vector2 position;
        private Vector3 scale;
        private LayoutElement element;
        private bool ignored;

        public override string Name => "Details";

        public override void Build(RectTransform root)
        {
        }

        public override void Tick()
        {
            DetailsScreen details = DetailsScreen.Instance;
            RectTransform root = PcHudLayer.Root;
            if (root == null || details == null || !details.gameObject.activeInHierarchy || !(details.transform is RectTransform rt))
            {
                PcLayout.DetailsTop = PcLayout.Height;
                return;
            }
            if (moved != rt)
            {
                Restore();
                moved = rt;
                position = rt.anchoredPosition;
                scale = rt.localScale;
                if (rt.TryGetComponent(out element))
                {
                    ignored = element.ignoreLayout;
                    element.ignoreLayout = true;
                }
            }
            Vector3 size = scale * PcLayout.GameShrink;
            if (rt.localScale != size)
            {
                rt.localScale = size;
            }
            rt.GetWorldCorners(corners);
            float bottom = root.InverseTransformPoint(corners[0]).y;
            float target = root.rect.yMax - (PcLayout.RightStackTop - PcLayout.Gap);
            float shift = target - bottom;
            if (Mathf.Abs(shift) > 0.5f)
            {
                rt.position += root.TransformVector(new Vector3(0f, shift, 0f));
            }
            PcLayout.DetailsTop = root.rect.yMax - (root.InverseTransformPoint(corners[1]).y + shift);
        }

        private void Restore()
        {
            if (moved != null)
            {
                moved.anchoredPosition = position;
                moved.localScale = scale;
                if (element != null)
                {
                    element.ignoreLayout = ignored;
                }
            }
            moved = null;
            element = null;
        }

        public override void Forget()
        {
            Restore();
            PcLayout.DetailsTop = PcLayout.Height;
        }
    }
}
