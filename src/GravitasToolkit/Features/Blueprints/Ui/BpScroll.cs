using GravitasToolkit.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// A clipped vertical scroll area without per-frame work: the wheel and the thumb move the content; nothing runs
    /// between events (unlike ScrollRect's LateUpdate). The owner sets <see cref="ContentHeight"/> after filling
    /// <see cref="Content"/> (top-left placement, y down).
    /// </summary>
    internal sealed class BpScroll : MonoBehaviour, IScrollHandler
    {
        private const float WheelStep = 40f;
        public RectTransform Viewport;
        public RectTransform Content;
        private RectTransform thumb;
        private float contentHeight;
        private float offset;
        private float dragStartOffset;
        private float dragStartY;

        /// <summary>Raised after the offset changed (the tree re-binds its pooled rows).</summary>
        public System.Action Scrolled;

        public float Offset => offset;

        public float ViewHeight => Viewport.rect.height;

        public static BpScroll Create(RectTransform parent, string name)
        {
            RectTransform viewport = UiKit.Fill(parent, name);
            UiKit.Image(viewport, Color.clear, null, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            BpScroll scroll = viewport.gameObject.AddComponent<BpScroll>();
            scroll.Viewport = viewport;
            RectTransform content = UiKit.Rect(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.offsetMin = new Vector2(0f, -10f);
            content.offsetMax = new Vector2(0f, 0f);
            scroll.Content = content;
            RectTransform track = UiKit.Rect(viewport, "Track");
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(1f, 1f);
            track.offsetMin = new Vector2(-7f, 2f);
            track.offsetMax = new Vector2(-1f, -2f);
            RectTransform thumb = UiKit.Rect(track, "Thumb");
            UiKit.Image(thumb, UiPalette.ScrollThumb, UiGlyphs.Pill, true);
            scroll.thumb = thumb;
            UiPointer drag = thumb.gameObject.AddComponent<UiPointer>();
            drag.BeginDrag = e =>
            {
                scroll.dragStartOffset = scroll.offset;
                scroll.dragStartY = e.position.y;
            };
            drag.Dragging = e => scroll.DragThumb(e);
            drag.EndDrag = e => { };
            return scroll;
        }

        public float ContentHeight
        {
            get => contentHeight;
            set
            {
                contentHeight = value;
                Content.sizeDelta = new Vector2(Content.sizeDelta.x, value);
                SetOffset(offset);
            }
        }

        public void SetOffset(float value)
        {
            float max = Mathf.Max(0f, contentHeight - Viewport.rect.height);
            offset = Mathf.Clamp(value, 0f, max);
            Content.anchoredPosition = new Vector2(0f, offset);
            UpdateThumb(max);
            Scrolled?.Invoke();
        }

        /// <summary>Scrolls just enough to show the band [top, bottom] of the content.</summary>
        public void Reveal(float top, float bottom)
        {
            float view = Viewport.rect.height;
            if (top < offset)
            {
                SetOffset(top);
            }
            else if (bottom > offset + view)
            {
                SetOffset(bottom - view);
            }
        }

        private void UpdateThumb(float max)
        {
            if (thumb == null)
            {
                return;
            }
            RectTransform track = (RectTransform)thumb.parent;
            float trackHeight = track.rect.height;
            bool show = max > 0.5f && trackHeight > 10f;
            thumb.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }
            float view = Viewport.rect.height;
            float h = Mathf.Max(20f, trackHeight * view / Mathf.Max(view, contentHeight));
            float y = (trackHeight - h) * (offset / max);
            thumb.anchorMin = new Vector2(0f, 1f);
            thumb.anchorMax = new Vector2(1f, 1f);
            thumb.pivot = new Vector2(0.5f, 1f);
            thumb.anchoredPosition = new Vector2(0f, -y);
            thumb.sizeDelta = new Vector2(0f, h);
        }

        private void DragThumb(PointerEventData e)
        {
            RectTransform track = (RectTransform)thumb.parent;
            float trackHeight = track.rect.height;
            float view = Viewport.rect.height;
            float max = Mathf.Max(0f, contentHeight - view);
            float h = Mathf.Max(20f, trackHeight * view / Mathf.Max(view, contentHeight));
            float free = Mathf.Max(1f, trackHeight - h);
            Canvas canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            float dy = (dragStartY - e.position.y) / Mathf.Max(0.01f, scale);
            SetOffset(dragStartOffset + dy / free * max);
        }

        public void OnScroll(PointerEventData e)
        {
            SetOffset(offset - e.scrollDelta.y * WheelStep);
        }
    }
}
