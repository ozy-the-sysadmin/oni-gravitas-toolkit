using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// A touch that tells a tap from a long press: <see cref="OnHold"/> runs once the finger has stayed for
    /// <see cref="HoldSeconds"/> (the tap is then dropped), <see cref="OnTap"/> when it lifts sooner. Sliding off cancels.
    /// The rectangle needs a raycast target (a fill).
    /// </summary>
    internal sealed class DeckPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float HoldSeconds = 0.5f;

        public System.Action OnTap, OnHold;
        private float downAt = -1f;

        public void OnPointerDown(PointerEventData data)
        {
            downAt = Time.unscaledTime;
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (downAt >= 0f)
            {
                downAt = -1f;
                Run(OnTap);
            }
        }

        public void OnPointerExit(PointerEventData data)
        {
            downAt = -1f;
        }

        private void Update()
        {
            if (downAt >= 0f && Time.unscaledTime - downAt >= HoldSeconds)
            {
                downAt = -1f;
                Run(OnHold);
            }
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
