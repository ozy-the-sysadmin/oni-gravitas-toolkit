using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// Keeps a Duplicant portrait inside the scroll view it sits in. The head is a KAnim mesh on its own CanvasRenderer,
    /// which RectMask2D ignores (it clips Graphics only), so a portrait scrolled out of view kept drawing over the panel
    /// around it. This registers the portrait with the nearest RectMask2D the way a Graphic does and hides the head while
    /// its box, hat included, is not wholly inside the visible area. Hiding, not cutting: the KAnim UI shader draws
    /// nothing at all under CanvasRenderer rect clipping. The mask hands a plain IClippable its visible area only when
    /// that area changes, never a cull, so the check runs each frame here, as the content scrolls under it.
    /// </summary>
    internal sealed class PortraitClip : MonoBehaviour, IClippable
    {
        // Hats and helmets reach about a third of the box's height above it.
        private const float HatReach = 0.35f;
        private const float Tolerance = 0.5f;

        private readonly Vector3[] corners = new Vector3[4];
        private RectMask2D mask;
        private CanvasRenderer canvasRenderer;
        private RectTransform box;
        private Transform root;
        private Rect clip;
        private bool clipValid;

        public RectTransform rectTransform => (RectTransform)transform;

        /// <summary>Clips the portrait under <paramref name="widget"/>, judged by <paramref name="box"/>'s area.</summary>
        public static void Attach(GameObject widget, RectTransform box)
        {
            KBatchedAnimController anim = widget.GetComponentInChildren<KBatchedAnimController>(true);
            if (anim != null)
            {
                anim.gameObject.AddComponent<PortraitClip>().box = box;
            }
        }

        private void OnEnable() => RecalculateClipping();

        private void OnDisable() => SetMask(null);

        private void OnTransformParentChanged() => RecalculateClipping();

        private void OnCanvasHierarchyChanged() => RecalculateClipping();

        public void RecalculateClipping()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            root = canvas != null ? canvas.rootCanvas.transform : null;
            SetMask(isActiveAndEnabled ? MaskUtilities.GetRectMaskForClippable(this) : null);
        }

        private void SetMask(RectMask2D m)
        {
            if (m == mask)
            {
                return;
            }
            if (mask != null)
            {
                mask.RemoveClippable(this);
            }
            mask = m;
            if (mask != null)
            {
                mask.AddClippable(this);
            }
            else
            {
                SetCull(false);
            }
        }

        private void LateUpdate()
        {
            if (mask != null)
            {
                SetCull(!clipValid || !Inside(clip));
            }
        }

        public void Cull(Rect clipRect, bool validRect) => SetClipRect(clipRect, validRect);

        /// <summary>The mask's visible area, its parents' included, in root canvas space.</summary>
        public void SetClipRect(Rect clipRect, bool validRect)
        {
            clip = clipRect;
            clipValid = validRect;
        }

        public void SetClipSoftness(Vector2 clipSoftness)
        {
        }

        private void SetCull(bool cull)
        {
            // The game adds the head's CanvasRenderer once the anim has its batch, after the widget is built.
            if (canvasRenderer == null)
            {
                canvasRenderer = GetComponent<CanvasRenderer>();
            }
            if (canvasRenderer != null && canvasRenderer.cull != cull)
            {
                canvasRenderer.cull = cull;
            }
        }

        private bool Inside(Rect area)
        {
            (box != null ? box : rectTransform).GetWorldCorners(corners);
            if (root != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    corners[i] = root.InverseTransformPoint(corners[i]);
                }
            }
            float xMin = corners[0].x, yMin = corners[0].y, xMax = corners[2].x, yMax = corners[2].y;
            yMax += (yMax - yMin) * HatReach;
            return xMin >= area.xMin - Tolerance && xMax <= area.xMax + Tolerance && yMin >= area.yMin - Tolerance && yMax <= area.yMax + Tolerance;
        }
    }
}
