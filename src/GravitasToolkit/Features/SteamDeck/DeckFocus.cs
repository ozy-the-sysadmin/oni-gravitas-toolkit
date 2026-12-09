using System;
using GravitasToolkit.Core;
using GravitasToolkit.Features.SteamDeck.Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Settings focus: with something selected, the D-pad (or the Actions wheel's Settings) walks the selected thing's
    /// settings and details. A white ring sits on the control; the D-pad moves it to the nearest control that way (held, it
    /// repeats), ← → move a slider; A presses, ticks or opens the control; L1 / R1 move a slider by a tenth of its range;
    /// B goes back to the selection. Any other button leaves focus first, then does what it does. The cursor stays free:
    /// moved away from where the ring left it, A is a click under the cursor and leaves focus.
    /// </summary>
    internal sealed class DeckFocus : IDeckMode
    {
        private const float FirstRepeat = 0.35f;
        private const float Repeat = 0.12f;
        private const float SliderStep = 0.05f;
        private const float SliderBump = 0.1f;

        private static RectTransform ring;
        private static readonly Vector3[] corners = new Vector3[4];

        private RectTransform current;
        private Vector2Int held;
        private float nextAt;
        /// <summary>The cursor's point when focus opened or the ring last moved.</summary>
        private Vector2 placedAt;

        /// <summary>The control the ring is on.</summary>
        public RectTransform Current => current;

        /// <summary>Enters focus on what is selected; a negative sound when its panel has no control.</summary>
        public static void Enter()
        {
            DetailsScreen details = DetailsScreen.Instance;
            RectTransform first = details != null && details.isActiveAndEnabled ? DeckPanel.First(details) : null;
            if (first == null)
            {
                DeckWheels.PlaySound("Negative");
                return;
            }
            DeckInput.Open(new DeckFocus { current = first, placedAt = DeckCursor.Position });
            DeckWheels.PlaySound("HUD_Mouseover");
        }

        public bool OnButton(global::Action action, bool down)
        {
            switch (action)
            {
                case global::Action.ManageSkills:
                case global::Action.ManageResearch:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                    Vector2Int dir = Direction(action);
                    if (down)
                    {
                        held = dir;
                        nextAt = Time.unscaledTime + FirstRepeat;
                        Step(dir);
                    }
                    else if (held == dir)
                    {
                        held = Vector2Int.zero;
                    }
                    return true;
                case global::Action.MouseLeft:
                    if (down)
                    {
                        if (!DeckCursor.StillAt(placedAt))
                        {
                            return false;
                        }
                        Press();
                    }
                    return true;
                case global::Action.MouseRight:
                    if (down)
                    {
                        DeckInput.Open(null);
                    }
                    return true;
                case global::Action.ZoomIn:
                case global::Action.ZoomOut:
                    if (down)
                    {
                        Slider slider = SliderOf(current);
                        if (slider == null || !DeckPanel.StepSlider(slider, action == global::Action.ZoomIn ? SliderBump : -SliderBump))
                        {
                            DeckHaptics.Firm();
                        }
                    }
                    return true;
                default:
                    return false;
            }
        }

        private static Vector2Int Direction(global::Action dpad)
        {
            switch (dpad)
            {
                case global::Action.ManageSkills: return Vector2Int.up;
                case global::Action.ManageResearch: return Vector2Int.right;
                case global::Action.ManageStarmap: return Vector2Int.down;
                default: return Vector2Int.left;
            }
        }

        private void Step(Vector2Int dir)
        {
            DetailsScreen details = DetailsScreen.Instance;
            if (details == null || !details.isActiveAndEnabled)
            {
                DeckInput.Open(null);
                return;
            }
            if (dir.x != 0)
            {
                Slider slider = SliderOf(current);
                if (slider != null)
                {
                    if (!DeckPanel.StepSlider(slider, dir.x * SliderStep))
                    {
                        DeckHaptics.Firm();
                    }
                    return;
                }
            }
            if (current != null)
            {
                // Walk from the ring's control, wherever the cursor drifted.
                DeckCursor.MoveTo(DeckCursor.ScreenCentre(current));
            }
            if (DeckPanel.Walk(details, dir.x, dir.y))
            {
                current = DeckPanel.LastTarget;
                DeckHaptics.Tick();
            }
            else
            {
                DeckHaptics.Firm();
            }
            placedAt = DeckCursor.Position;
        }

        private static Slider SliderOf(RectTransform rt)
        {
            Slider slider = rt != null ? rt.GetComponentInParent<Slider>() : null;
            return slider != null && slider.IsInteractable() ? slider : null;
        }

        /// <summary>A, as a click on the control: the game's buttons, toggles and rows act on the click.</summary>
        private void Press()
        {
            if (current == null || SliderOf(current) != null)
            {
                return;
            }
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null)
            {
                return;
            }
            try
            {
                PointerEventData data = new PointerEventData(events)
                {
                    button = PointerEventData.InputButton.Left,
                    position = DeckCursor.ScreenCentre(current),
                };
                GameObject go = current.gameObject;
                ExecuteEvents.Execute(go, data, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(go, data, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(go, data, ExecuteEvents.pointerClickHandler);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.FocusPress", e);
            }
        }

        public bool HoldsCursor => false;

        public void Tick(Vector2 stick)
        {
            DetailsScreen details = DetailsScreen.Instance;
            if (details == null || !details.isActiveAndEnabled || SelectTool.Instance == null || SelectTool.Instance.selected == null)
            {
                DeckInput.Open(null);
                return;
            }
            if (held != Vector2Int.zero && Time.unscaledTime >= nextAt)
            {
                nextAt = Time.unscaledTime + Repeat;
                Step(held);
            }
            DrawRing();
        }

        /// <summary>The ring follows the control (the column scrolls, a row opens); gone with it, the ring goes too.</summary>
        private void DrawRing()
        {
            RectTransform root = DeckHud.Root;
            if (current == null || !current.gameObject.activeInHierarchy || root == null)
            {
                if (ring != null)
                {
                    ring.gameObject.SetActive(false);
                }
                return;
            }
            if (ring == null)
            {
                ring = UiKit.Rect(root, "GravitasToolkitDeckFocus");
                ring.anchorMin = ring.anchorMax = ring.pivot = Vector2.zero;
                UiKit.Image(UiKit.Fill(ring, "Shade", -1f, -1f, -1f, -1f), new Color(0f, 0f, 0f, 0.85f), UiGlyphs.Outline).raycastTarget = false;
                UiKit.Image(UiKit.Fill(ring, "Ring"), Color.white, UiGlyphs.Outline).raycastTarget = false;
                foreach (Image image in ring.GetComponentsInChildren<Image>(true))
                {
                    image.type = Image.Type.Sliced;
                }
            }
            ring.gameObject.SetActive(true);
            ring.SetAsLastSibling();
            current.GetWorldCorners(corners);
            Vector2 low = UiKit.Local(root, RectTransformUtility.WorldToScreenPoint(null, corners[0])) - root.rect.min;
            Vector2 high = UiKit.Local(root, RectTransformUtility.WorldToScreenPoint(null, corners[2])) - root.rect.min;
            ring.anchoredPosition = low - new Vector2(3f, 3f);
            ring.sizeDelta = high - low + new Vector2(6f, 6f);
        }

        public void Close()
        {
            if (ring != null)
            {
                ring.gameObject.SetActive(false);
            }
        }

        public static void Forget()
        {
            if (ring != null)
            {
                UnityEngine.Object.Destroy(ring.gameObject);
            }
            ring = null;
        }
    }
}
