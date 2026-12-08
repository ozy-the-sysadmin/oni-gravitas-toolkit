using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// While the cursor is over the selected object's panel (DetailsScreen and its side screens), the camera stick walks
    /// it: up and down put the cursor on the next control above or below, so A presses it as a click would; left and
    /// right step a slider under the cursor, or move to the next control on the same row. The camera does not pan then.
    /// </summary>
    internal static class DeckPanel
    {
        private const float StepThreshold = 0.5f;
        private const float FirstRepeat = 0.35f;
        private const float Repeat = 0.13f;
        private const float SliderSteps = 20f;
        /// <summary>Controls whose centres are this close vertically share a row (pixels at 1080p).</summary>
        private const float RowTolerance = 8f;

        private static readonly List<IPointerClickHandler> clickables = new List<IPointerClickHandler>(64);
        private static readonly List<Selectable> selectables = new List<Selectable>(64);
        private static readonly List<Vector2> targets = new List<Vector2>(128);
        private static readonly List<RectTransform> targetRects = new List<RectTransform>(128);
        private static readonly List<UiSlider> uiSliders = new List<UiSlider>(16);
        private static readonly List<RaycastResult> hits = new List<RaycastResult>(16);
        private static PointerEventData probe;
        private static UnityEngine.EventSystems.EventSystem probeEvents;

        /// <summary>The control the last walk landed on.</summary>
        public static RectTransform LastTarget { get; private set; }
        private static Vector2Int lastStep;
        private static float nextStepAt;

        /// <summary>The camera stick walks the panel right now.</summary>
        public static bool Walking { get; private set; }

        public static bool HoldsCamera => Walking;

        public static void Tick()
        {
            DetailsScreen details = DetailsScreen.Instance;
            bool walk = Options.Instance.SteamDeckPanels && SteamDeck.Engaged && DeckInput.Mode == null
                && details != null && details.isActiveAndEnabled && details.GetMouseOver;
            Walking = walk;
            if (!walk)
            {
                lastStep = Vector2Int.zero;
                return;
            }
            Vector2 stick = DeckInput.CameraStick();
            Vector2Int step = Vector2Int.zero;
            if (Mathf.Abs(stick.y) >= StepThreshold && Mathf.Abs(stick.y) >= Mathf.Abs(stick.x))
            {
                step.y = stick.y > 0f ? 1 : -1;
            }
            else if (Mathf.Abs(stick.x) >= StepThreshold)
            {
                step.x = stick.x > 0f ? 1 : -1;
            }
            if (step == Vector2Int.zero)
            {
                lastStep = step;
                return;
            }
            float now = Time.unscaledTime;
            if (step == lastStep && now < nextStepAt)
            {
                return;
            }
            nextStepAt = now + (step == lastStep ? Repeat : FirstRepeat);
            lastStep = step;
            if (step.y != 0)
            {
                Walk(details, 0, step.y);
            }
            else if (!StepSlider(step.x))
            {
                Walk(details, step.x, 0);
            }
        }

        /// <summary>
        /// Moves the cursor to the nearest control under <paramref name="root"/> in a direction (screen y up). With
        /// <paramref name="reachableOnly"/>, only controls a click would reach: not behind a veil or a popover, not
        /// clipped out of a scroll view.
        /// </summary>
        internal static bool Walk(Component root, int dx, int dy, bool reachableOnly = false)
        {
            Collect(root, reachableOnly);
            Vector2 from = new Vector2(KInputManager.virtualCursorPos.x, KInputManager.virtualCursorPos.y);
            float row = RowTolerance * Screen.height / 1080f;
            Vector2 best = Vector2.zero;
            RectTransform bestRect = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < targets.Count; i++)
            {
                Vector2 t = targets[i];
                Vector2 d = t - from;
                float score;
                if (dy != 0)
                {
                    if (d.y * dy <= row)
                    {
                        continue;
                    }
                    score = Mathf.Abs(d.y) * 4f + Mathf.Abs(d.x);
                }
                else
                {
                    if (Mathf.Abs(d.y) > row || d.x * dx <= 1f)
                    {
                        continue;
                    }
                    score = Mathf.Abs(d.x);
                }
                if (score < bestScore)
                {
                    bestScore = score;
                    best = t;
                    bestRect = targetRects[i];
                }
            }
            if (bestScore == float.MaxValue)
            {
                return false;
            }
            LastTarget = bestRect;
            DeckCursor.MoveTo(best);
            DeckWheels.PlaySound("HUD_Mouseover");
            return true;
        }

        /// <summary>
        /// The first control in reading order: in the side screen when one is shown (it holds the settings), else in the
        /// details. The cursor goes there; null when the panel has none.
        /// </summary>
        internal static RectTransform First(DetailsScreen details)
        {
            Collect(details);
            RectTransform side = details.sideScreen != null && details.sideScreen.activeInHierarchy ? details.sideScreen.transform as RectTransform : null;
            float row = RowTolerance * Screen.height / 1080f;
            int best = -1;
            for (int pass = 0; pass < 2 && best < 0; pass++)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (pass == 0 && (side == null || !targetRects[i].IsChildOf(side)))
                    {
                        continue;
                    }
                    if (best < 0 || targets[i].y > targets[best].y + row || Mathf.Abs(targets[i].y - targets[best].y) <= row && targets[i].x < targets[best].x)
                    {
                        best = i;
                    }
                }
            }
            if (best < 0)
            {
                return null;
            }
            LastTarget = targetRects[best];
            DeckCursor.MoveTo(targets[best]);
            return LastTarget;
        }

        /// <summary>
        /// The first control a click would reach under <paramref name="root"/>, in reading order; the cursor goes there.
        /// Null when there is none.
        /// </summary>
        internal static RectTransform FirstReachable(Component root)
        {
            Collect(root, reachableOnly: true);
            float row = RowTolerance * Screen.height / 1080f;
            int best = -1;
            for (int i = 0; i < targets.Count; i++)
            {
                if (best < 0 || targets[i].y > targets[best].y + row || Mathf.Abs(targets[i].y - targets[best].y) <= row && targets[i].x < targets[best].x)
                {
                    best = i;
                }
            }
            if (best < 0)
            {
                return null;
            }
            LastTarget = targetRects[best];
            DeckCursor.MoveTo(targets[best]);
            DeckWheels.PlaySound("HUD_Mouseover");
            return LastTarget;
        }

        /// <summary>The cursor rests on one of the controls a click would reach under <paramref name="root"/>.</summary>
        internal static bool CursorOnTarget(Component root)
        {
            Collect(root, reachableOnly: true);
            GameObject hit = HitAtCursor();
            if (hit == null)
            {
                return false;
            }
            foreach (RectTransform rt in targetRects)
            {
                if (rt != null && hit.transform.IsChildOf(rt))
                {
                    return true;
                }
            }
            return false;
        }

        private static void Collect(Component root, bool reachableOnly = false)
        {
            targets.Clear();
            targetRects.Clear();
            root.GetComponentsInChildren(false, clickables);
            foreach (IPointerClickHandler handler in clickables)
            {
                if (handler is Component c && c.transform is RectTransform rt && !(c is Selectable s && !s.IsInteractable()))
                {
                    AddTarget(rt, reachableOnly);
                }
            }
            root.GetComponentsInChildren(false, selectables);
            foreach (Selectable selectable in selectables)
            {
                if (selectable is Slider && selectable.IsInteractable() && selectable.transform is RectTransform rt)
                {
                    AddTarget(rt, reachableOnly);
                }
            }
            root.GetComponentsInChildren(false, uiSliders);
            foreach (UiSlider slider in uiSliders)
            {
                AddTarget((RectTransform)slider.transform, reachableOnly);
            }
        }

        private static void AddTarget(RectTransform rt, bool reachableOnly)
        {
            Vector2 centre = DeckCursor.ScreenCentre(rt);
            if (centre.x < 0f || centre.y < 0f || centre.x > Screen.width || centre.y > Screen.height)
            {
                return;
            }
            if (reachableOnly && !Reachable(rt, centre))
            {
                return;
            }
            targets.Add(centre);
            targetRects.Add(rt);
        }

        /// <summary>A click at the control's centre would land on it, and it is not a full-screen veil.</summary>
        private static bool Reachable(RectTransform rt, Vector2 centre)
        {
            Vector2 size = rt.rect.size * rt.lossyScale.y;
            if (size.x > Screen.width * 0.6f && size.y > Screen.height * 0.6f)
            {
                return false;
            }
            GameObject hit = HitAt(centre);
            return hit != null && hit.transform.IsChildOf(rt);
        }

        /// <summary>What a click at this screen point would land on, or null.</summary>
        internal static GameObject HitAt(Vector2 screen)
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null)
            {
                return null;
            }
            if (probe == null || probeEvents != events)
            {
                probe = new PointerEventData(events);
                probeEvents = events;
            }
            probe.position = screen;
            hits.Clear();
            events.RaycastAll(probe, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        /// <summary>What a click at the virtual cursor would land on, or null.</summary>
        internal static GameObject HitAtCursor()
        {
            return HitAt(new Vector2(KInputManager.virtualCursorPos.x, KInputManager.virtualCursorPos.y));
        }

        /// <summary>Moves a slider by <paramref name="fraction"/> of its range (at least one for whole numbers); false at an end.</summary>
        internal static bool StepSlider(Slider slider, float fraction)
        {
            float step = (slider.maxValue - slider.minValue) * fraction;
            if (slider.wholeNumbers)
            {
                step = Mathf.Sign(fraction) * Mathf.Max(1f, Mathf.Round(Mathf.Abs(step)));
            }
            float value = Mathf.Clamp(slider.value + step, slider.minValue, slider.maxValue);
            if (Mathf.Approximately(value, slider.value))
            {
                return false;
            }
            slider.value = value;
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (slider is KSlider k && events != null)
            {
                k.OnPointerUp(new PointerEventData(events));
            }
            return true;
        }

        /// <summary>Steps the slider under the cursor by a twentieth of its range (one for whole numbers).</summary>
        private static bool StepSlider(int dir)
        {
            RectTransform target = DeckCursor.Target;
            Slider slider = target != null ? target.GetComponentInParent<Slider>() : null;
            if (slider == null || !slider.IsInteractable())
            {
                return false;
            }
            // Side screens apply a slider's value when its handle is released (StepSlider does as the release does).
            StepSlider(slider, dir / SliderSteps);
            return true;
        }

        public static void Forget()
        {
            Walking = false;
            clickables.Clear();
            selectables.Clear();
            uiSliders.Clear();
            probe = null;
            probeEvents = null;
            targets.Clear();
            targetRects.Clear();
            LastTarget = null;
        }
    }
}
