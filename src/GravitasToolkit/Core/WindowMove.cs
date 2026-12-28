using System;
using System.Collections.Generic;
using OniKit.Ui;
using PeterHan.PLib.Options;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Lets the player drag a window by its title; the controls in it keep their clicks. Each window has a name of its own
    /// (<see cref="key"/>) and stays where it was put, also when it is drawn again and in the next session
    /// (<see cref="Options.WindowPlaces"/>, the player's, never the save's): kept as shares of the screen, so that another
    /// resolution or interface scale finds it again. Part of the title always stays on the screen. A double click puts the
    /// window back where it opens by itself.
    ///
    /// The window's owner places it as if it never moved, as often as it likes: a new place of the owner's, a new size of the
    /// window or of the screen is noticed before the frame is drawn, and the player's place applies again.
    ///
    /// It is no click handler: the Deck's cursor would take the title for a button.
    /// </summary>
    internal sealed class WindowMove : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>What stays on the screen of a window pushed over an edge: this much of its width, and this much under its top.</summary>
        private const float ReachX = 200f, ReachY = 64f;

        private const float DoubleClickSeconds = 0.3f, DoubleClickPixels = 12f;

        private static readonly Vector3[] corners = new Vector3[4];
        private static WindowMove dragged;

        /// <summary>Runs each time the window was put somewhere: what stands beside it follows.</summary>
        public System.Action Placed;

        private RectTransform window;
        private RectTransform room;
        private string key;
        /// <summary>Where the owner put it, and where it stands now, as the window's own anchored position.</summary>
        private Vector2 home, stands;
        /// <summary>Where it stands on the screen: a parent may move.</summary>
        private Vector3 stood;
        private Vector2 roomSize, windowSize;
        private Vector3 windowScale;
        /// <summary>The player's place; null: the owner's.</summary>
        private float[] place;
        private Vector2 grab;
        private bool hover;
        private float pressedTime = float.MinValue;
        private Vector2 pressedAt;
        /// <summary>The button went down for the second click, which starts no drag.</summary>
        private bool second;

        /// <summary>The player put it somewhere else than where it opens.</summary>
        public bool Moved => place != null;

        /// <summary>
        /// A window whose title is <paramref name="height"/> high. Call it before the title's controls are drawn: they lie over it.
        /// </summary>
        public static WindowMove Title(RectTransform window, float height, string key)
        {
            RectTransform band = UiKit.Fill(window, "Title band");
            band.anchorMin = new Vector2(0f, 1f);
            band.anchorMax = Vector2.one;
            band.pivot = new Vector2(0f, 1f);
            band.anchoredPosition = Vector2.zero;
            band.sizeDelta = new Vector2(0f, height);
            UiKit.Image(band, Color.clear, null, true);
            return On(band.gameObject, window, key);
        }

        /// <summary>The same for a title with a picture of its own (or the window itself: every part of it that is no control moves it).</summary>
        public static WindowMove On(GameObject title, RectTransform window, string key)
        {
            if (title.TryGetComponent(out Graphic back))
            {
                back.raycastTarget = true;
            }
            WindowMove move = title.AddComponent<WindowMove>();
            move.window = window;
            move.key = key;
            move.home = move.stands = window.anchoredPosition;
            if (Options.Instance.WindowPlaces.TryGetValue(key, out float[] kept) && kept != null && kept.Length == 2)
            {
                move.place = kept;
                move.Apply();
            }
            return move;
        }

        /// <summary>The same for a dialog of the kit; its owner may fill and size it again.</summary>
        public static WindowMove On(UiSheet sheet, bool staged, string key)
        {
            RectTransform window = (RectTransform)sheet.transform.Find(staged ? "Stage/Window" : "Window");
            return On(window.Find("Inner/Title").gameObject, window, key);
        }

        /// <summary>
        /// The window is the game's and gets its title back. It stays where it is: the owner puts it in its place again.
        /// </summary>
        public void Release()
        {
            Drop();
            window = null;
            Destroy(this);
        }

        /// <summary>The whole screen, in the units of its canvas; false while the window is on none.</summary>
        private bool InRoom()
        {
            if (room == null)
            {
                Canvas canvas = window != null ? window.GetComponentInParent<Canvas>(true) : null;
                room = canvas != null ? (RectTransform)canvas.rootCanvas.transform : null;
            }
            return room != null;
        }

        /// <summary>The window's top left corner from the screen's, y down.</summary>
        private Vector2 TopLeft(out float width)
        {
            window.GetWorldCorners(corners);
            Vector2 at = room.InverseTransformPoint(corners[1]);
            width = room.InverseTransformPoint(corners[2]).x - at.x;
            return FromCorner(at);
        }

        private Vector2 FromCorner(Vector2 inRoom) => new Vector2(inRoom.x - room.rect.xMin, room.rect.yMax - inRoom.y);

        private void Put(Vector2 at)
        {
            Vector2 now = TopLeft(out float width);
            Vector2 size = room.rect.size;
            at.x = Mathf.Clamp(at.x, ReachX - width, size.x - ReachX);
            at.y = Mathf.Clamp(at.y, 0f, Mathf.Max(0f, size.y - ReachY));
            window.position += room.TransformVector(at.x - now.x, now.y - at.y, 0f);
        }

        /// <summary>Puts it at the player's place, else back at the owner's.</summary>
        private void Apply()
        {
            if (window == null || !InRoom())
            {
                return;
            }
            roomSize = room.rect.size;
            windowSize = window.rect.size;
            windowScale = window.localScale;
            window.anchoredPosition = home;
            if (place != null)
            {
                TopLeft(out float width);
                Put(new Vector2(place[0] * roomSize.x - width / 2f, place[1] * roomSize.y));
            }
            Settled();
        }

        private void Settled()
        {
            stands = window.anchoredPosition;
            stood = window.position;
            try
            {
                Placed?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("WindowMove." + key, e);
            }
        }

        private void LateUpdate()
        {
            if (window == null || !InRoom())
            {
                return;
            }
            bool again = window.anchoredPosition != stands;
            if (again)
            {
                home = window.anchoredPosition;
            }
            if (again || place != null && (window.position != stood || room.rect.size != roomSize || window.rect.size != windowSize
                || window.localScale != windowScale))
            {
                Apply();
            }
        }

        private bool Pointer(Vector2 screen, Camera camera, out Vector2 at)
        {
            bool found = RectTransformUtility.ScreenPointToLocalPointInRectangle(room, screen, camera, out at);
            at = FromCorner(at);
            return found;
        }

        /// <summary>The press was on the title itself, not on a control in it.</summary>
        private bool OnTitle(PointerEventData e)
        {
            GameObject pressed = e.pointerPressRaycast.gameObject;
            return e.button == PointerEventData.InputButton.Left && !InTitle(ExecuteEvents.GetEventHandler<IPointerClickHandler>(pressed))
                && !InTitle(ExecuteEvents.GetEventHandler<IPointerDownHandler>(pressed));
        }

        private bool InTitle(GameObject control) => control != null && control.transform.IsChildOf(transform);

        /// <summary>Each press, before it is known to be a drag.</summary>
        public void OnInitializePotentialDrag(PointerEventData e)
        {
            if (!OnTitle(e))
            {
                return;
            }
            second = Time.unscaledTime - pressedTime < DoubleClickSeconds && (e.position - pressedAt).sqrMagnitude < DoubleClickPixels * DoubleClickPixels;
            pressedTime = second ? float.MinValue : Time.unscaledTime;
            pressedAt = e.position;
            if (second && place != null)
            {
                place = null;
                Apply();
                Keep();
            }
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (!second && window != null && InRoom() && OnTitle(e) && Pointer(e.pressPosition, e.pressEventCamera, out Vector2 at))
            {
                grab = at - TopLeft(out _);
                dragged = this;
            }
        }

        public void OnDrag(PointerEventData e)
        {
            if (dragged == this && Pointer(e.position, e.pressEventCamera, out Vector2 at))
            {
                Put(at - grab);
                at = TopLeft(out float width);
                Vector2 size = room.rect.size;
                // The middle of the title across the screen, its top down it.
                place = place ?? new float[2];
                place[0] = (at.x + width / 2f) / size.x;
                place[1] = at.y / size.y;
                Settled();
            }
        }

        public void OnEndDrag(PointerEventData e) => Drop();

        /// <summary>Lets go; the window stays where it is.</summary>
        private void Drop()
        {
            if (dragged == this)
            {
                dragged = null;
                Keep();
            }
        }

        private void Keep()
        {
            Dictionary<string, float[]> places = Options.Instance.WindowPlaces;
            if (place != null)
            {
                places[key] = place;
            }
            else
            {
                places.Remove(key);
            }
            try
            {
                POptions.WriteSettings(Options.Instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("WindowMove.Keep", e);
            }
        }

        public void OnPointerEnter(PointerEventData e) => ShowHand(true);

        public void OnPointerExit(PointerEventData e) => ShowHand(false);

        /// <summary>The game's hand, as over its links.</summary>
        private void ShowHand(bool on)
        {
            if (hover != on)
            {
                hover = on;
                InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
                if (tool != null)
                {
                    tool.SetLinkCursor(on);
                }
            }
        }

        /// <summary>Closed, drawn again or destroyed under the mouse.</summary>
        private void OnDisable()
        {
            Drop();
            ShowHand(false);
        }
    }
}
