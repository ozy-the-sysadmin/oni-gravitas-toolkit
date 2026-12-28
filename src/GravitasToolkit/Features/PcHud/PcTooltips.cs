using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Where tooltips stand while the interface is on. The game opens a tooltip under its widget and checks the screen's
    /// edges before the box has its size, so one opened at the bottom of the screen is cut.
    /// - A tooltip of ours opens above its block in the lower half of the screen (its button, in a tall block), under its
    ///   button in the upper half.
    /// - One of the selection card opens beside the card.
    /// - Every tooltip is kept whole on the screen.
    /// The game leaves the box invisible for its first frame, so the move is never seen.
    /// </summary>
    internal sealed class PcTooltips : PcPart
    {
        private const float Gap = 8f;
        private const float Edge = 8f;
        /// <summary>A block up to this tall (the bottom bars and the rows over them) is cleared whole; else only the button.</summary>
        private const float BarLike = 150f;

        private static readonly Vector3[] corners = new Vector3[4];

        private GameObject widget;
        private RectTransform box;

        public override string Name => "Tooltips";

        public override void Build(RectTransform root)
        {
        }

        public override void Tick()
        {
            ToolTipScreen screen = ToolTipScreen.Instance;
            ToolTip tip = screen != null ? screen.tooltipSetting : null;
            RectTransform root = PcHudLayer.Root;
            if (tip == null || tip.worldSpace || root == null || screen.toolTipWidget == null || !screen.toolTipWidget.activeInHierarchy)
            {
                return;
            }
            if (widget != screen.toolTipWidget)
            {
                widget = screen.toolTipWidget;
                Image back = widget.GetComponentInChildren<Image>(true);
                box = back != null ? back.rectTransform : (RectTransform)widget.transform;
            }
            Rect now = InRoot(root, box);
            if (now.height < 1f)
            {
                return;
            }
            Vector2 target = now.min;
            if (tip.transform.IsChildOf(root) && tip.transform is RectTransform button)
            {
                Rect at = InRoot(root, button);
                RectTransform card = PcSelection.Card;
                target.x = at.center.x - now.width / 2f;
                if (card != null && button.IsChildOf(card))
                {
                    // Beside it, where it covers neither the buttons nor the rows next to the one it is about.
                    Rect whole = InRoot(root, card);
                    target.x = whole.xMin - Gap - now.width;
                    if (target.x < root.rect.xMin + Edge)
                    {
                        target.x = whole.xMax + Gap;
                    }
                    target.y = at.center.y - now.height / 2f;
                }
                else if (at.center.y < root.rect.center.y)
                {
                    Rect block = InRoot(root, BlockOf(root, button));
                    target.y = (block.height <= BarLike ? block.yMax : at.yMax) + Gap;
                }
                else
                {
                    target.y = at.yMin - Gap - now.height;
                }
            }
            Rect all = root.rect;
            // The left and top edges win when the box is larger than the screen: that is where its text starts.
            target.x = Mathf.Max(Mathf.Min(target.x, all.xMax - Edge - now.width), all.xMin + Edge);
            target.y = Mathf.Min(Mathf.Max(target.y, all.yMin + Edge), all.yMax - Edge - now.height);
            Vector2 shift = target - now.min;
            if (shift.sqrMagnitude > 0.25f)
            {
                widget.transform.position += root.TransformVector(shift);
            }
        }

        /// <summary>The block a widget belongs to: the ancestor right under a part's own container.</summary>
        private static RectTransform BlockOf(RectTransform root, RectTransform widget)
        {
            Transform t = widget;
            while (t.parent != null && t.parent.parent != null && t.parent.parent != root)
            {
                t = t.parent;
            }
            return t.parent != null && t.parent.parent == root ? (RectTransform)t : widget;
        }

        private static Rect InRoot(RectTransform root, RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            Vector2 min = root.InverseTransformPoint(corners[0]);
            Vector2 max = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public override void Forget()
        {
            widget = null;
            box = null;
        }
    }
}
