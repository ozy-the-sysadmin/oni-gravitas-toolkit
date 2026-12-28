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
    /// Lets the player drag a window by its title. On an object that takes the mouse behind the title's controls: these keep
    /// their clicks. Each window has a name of its own (<see cref="key"/>) and stays where it was put, also when it is drawn
    /// again and in the next session (<see cref="Options.WindowPlaces"/>, the player's, never the save's): kept as shares of the
    /// screen, so that another resolution or interface scale finds it again. Part of the title always stays on the screen. A
    /// double click puts the window back where it opens by itself.
    /// </summary>
    internal sealed class WindowMove : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>What stays on the screen of a window pushed over an edge: this much of its width, and this much under its top.</summary>
        private const float ReachX = 120f, ReachY = 64f;

        private static readonly Vector3[] corners = new Vector3[4];
        private static WindowMove dragged;

        private RectTransform window;
        private string key;
        private Vector2 home;
        private System.Action moved;
        private Vector2 grab;
        private bool hover;

        /// <summary>A window is being dragged: nothing is drawn again meanwhile.</summary>
        public static bool Dragging => dragged != null;

        /// <summary>The player put this window somewhere else.</summary>
        public static bool IsMoved(string key) => Options.Instance.WindowPlaces.ContainsKey(key);

        /// <summary>
        /// A window whose title is <paramref name="height"/> high (0: the whole window moves it). Call it when the window stands
        /// where it opens by itself, before its controls are drawn: they lie over the title. <paramref name="moved"/> runs when a drag ends.
        /// </summary>
        public static WindowMove Title(RectTransform window, float height, string key, System.Action moved = null)
        {
            RectTransform band = UiKit.Fill(window, "Title band");
            if (height > 0f)
            {
                band.anchorMin = new Vector2(0f, 1f);
                band.anchorMax = Vector2.one;
                band.pivot = new Vector2(0f, 1f);
                band.anchoredPosition = Vector2.zero;
                band.sizeDelta = new Vector2(0f, height);
            }
            UiKit.Image(band, Color.clear, null, true);
            return On(band.gameObject, window, key, moved);
        }

        /// <summary>The same for a title that is already there and takes the mouse.</summary>
        public static WindowMove On(GameObject title, RectTransform window, string key, System.Action moved = null)
        {
            WindowMove move = title.AddComponent<WindowMove>();
            move.window = window;
            move.key = key;
            move.moved = moved;
            move.home = move.TopLeft(out _);
            if (Options.Instance.WindowPlaces.TryGetValue(key, out float[] place) && place != null && place.Length == 2)
            {
                move.Put(move.FromShares(place));
            }
            return move;
        }

        private RectTransform Room => (RectTransform)window.parent;

        /// <summary>The window's top left corner from its parent's, y down, whatever its anchors.</summary>
        private Vector2 TopLeft(out float width)
        {
            window.GetWorldCorners(corners);
            Vector2 at = Room.InverseTransformPoint(corners[1]);
            width = Room.InverseTransformPoint(corners[2]).x - at.x;
            Rect room = Room.rect;
            return new Vector2(at.x - room.xMin, room.yMax - at.y);
        }

        private void Put(Vector2 at)
        {
            Vector2 now = TopLeft(out float width);
            Rect room = Room.rect;
            at.x = Mathf.Clamp(at.x, ReachX - width, room.width - ReachX);
            at.y = Mathf.Clamp(at.y, 0f, Mathf.Max(0f, room.height - ReachY));
            Vector3 step = new Vector3(at.x - now.x, now.y - at.y, 0f);
            window.localPosition += step;
        }

        /// <summary>The middle of the title across the screen, its top down the screen.</summary>
        private float[] ToShares()
        {
            Vector2 at = TopLeft(out float width);
            return new[] { (at.x + width / 2f) / Room.rect.width, at.y / Room.rect.height };
        }

        private Vector2 FromShares(float[] place)
        {
            TopLeft(out float width);
            return new Vector2(place[0] * Room.rect.width - width / 2f, place[1] * Room.rect.height);
        }

        private bool Pointer(PointerEventData e, out Vector2 at)
        {
            bool found = RectTransformUtility.ScreenPointToLocalPointInRectangle(Room, e.position, e.pressEventCamera, out at);
            at.y = -at.y;
            return found;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && window != null && Pointer(e, out Vector2 at))
            {
                grab = at - TopLeft(out _);
                dragged = this;
            }
        }

        public void OnDrag(PointerEventData e)
        {
            if (dragged == this && Pointer(e, out Vector2 at))
            {
                Put(at - grab);
            }
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (Drop())
            {
                Tell();
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && e.clickCount == 2 && IsMoved(key))
            {
                Put(home);
                Keep(null);
                Tell();
            }
        }

        /// <summary>Lets go; the window stays where it is.</summary>
        private bool Drop()
        {
            if (dragged != this)
            {
                return false;
            }
            dragged = null;
            if (window != null)
            {
                Keep(ToShares());
            }
            return true;
        }

        private void Keep(float[] place)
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

        private void Tell()
        {
            try
            {
                moved?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("WindowMove." + key, e);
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
