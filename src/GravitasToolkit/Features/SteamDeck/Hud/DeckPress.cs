using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// A row a finger can tap or swipe away, and the cursor point at. A sideways drag moves the row with the finger and
    /// fades it; let go past <see cref="SwipeDistance"/> it runs <see cref="OnSwipe"/>, else the row slides back. A tap
    /// runs <see cref="OnTap"/> (not after a drag). <see cref="OnHover"/> follows the pointer in and out. The rectangle
    /// needs a raycast target (a fill).
    /// </summary>
    internal sealed class DeckPress : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler,
        IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float SwipeDistance = 70f;

        public System.Action OnTap, OnSwipe;
        public System.Action<bool> OnHover;
        /// <summary>Whether the row may be swiped now (null: never).</summary>
        public System.Func<bool> CanSwipe;

        private RectTransform rect;
        private CanvasGroup fade;
        private float homeX, dragged;
        private bool dragging;

        private void Awake()
        {
            rect = (RectTransform)transform;
            fade = gameObject.AddComponent<CanvasGroup>();
        }

        public void OnPointerClick(PointerEventData data)
        {
            DeckInputLog.Pointer("press click", this, data);
            if (!data.dragging && data.button == PointerEventData.InputButton.Left)
            {
                Run(OnTap);
            }
        }

        public void OnPointerEnter(PointerEventData data) => OnHover?.Invoke(true);

        public void OnPointerExit(PointerEventData data) => OnHover?.Invoke(false);

        public void OnInitializePotentialDrag(PointerEventData data)
        {
            data.useDragThreshold = true;
        }

        public void OnBeginDrag(PointerEventData data)
        {
            dragging = CanSwipe != null && CanSwipe() && Mathf.Abs(data.delta.x) >= Mathf.Abs(data.delta.y);
            homeX = rect.anchoredPosition.x;
            dragged = 0f;
        }

        public void OnDrag(PointerEventData data)
        {
            if (!dragging)
            {
                return;
            }
            dragged += data.delta.x / Mathf.Max(0.01f, rect.lossyScale.x);
            Place(dragged);
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (!dragging)
            {
                return;
            }
            dragging = false;
            bool away = Mathf.Abs(dragged) >= SwipeDistance;
            Place(0f);
            if (away)
            {
                Run(OnSwipe);
            }
        }

        private void Place(float x)
        {
            rect.anchoredPosition = new Vector2(homeX + x, rect.anchoredPosition.y);
            fade.alpha = 1f - Mathf.Clamp01(Mathf.Abs(x) / (SwipeDistance * 2f));
        }

        private void Run(System.Action action)
        {
            try
            {
                action?.Invoke();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.Press." + name, e);
            }
        }
    }
}
