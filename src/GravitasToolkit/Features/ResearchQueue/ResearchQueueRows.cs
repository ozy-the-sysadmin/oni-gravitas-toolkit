using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Queue box's rows. A click centres the tree on the row's card and selects the row; under the pointer, or while
    /// selected (a tap on the Deck), up one, to the top and cancel take the place of its points. A row is dragged by
    /// itself: it lifts, a white line shows where it lands (red, with the row that needs it outlined, where it may not
    /// go), the list scrolls at its edges, Esc or a right-click puts it back. Rows carried along by a move flash, and the
    /// header says how many came. Nothing runs per frame unless a drag, a header note or a selection is live
    /// (<see cref="ResearchQueueBoxDriver"/>).
    /// </summary>
    internal sealed partial class ResearchQueue
    {
        private static LocString RowTooltip = "Click to show it in the tree, or drag it to move it.";
        private static LocString MoveUpTooltip = "Move up";
        private static LocString MoveTopTooltip = "Research it now";
        private static LocString CancelRowTooltip = "Cancel it, with any queued research that needs it.";
        private static LocString NeededFirstNote = "+{0} needed first";
        private static LocString NeedsItNote = "{0} needs it";

        private const float ActionWidth = 34f;
        private const float LiftShift = 14f;
        private const float EdgeZone = 24f;
        private const float EdgeSpeed = 420f;
        private const float NoteSeconds = 3f;
        private const float RowPitch = RowHeight + RowGap;

        private static readonly Color SelectedEdge = new Color32(0x9a, 0xa3, 0xc4, 0xff);
        private static readonly Color BlockedEdge = new Color32(0xe0, 0x52, 0x4f, 0xff);
        private static readonly Color LiftedBack = new Color32(0x4d, 0x53, 0x6c, 0xff);
        private static readonly Color FlashBack = new Color32(0x6f, 0x78, 0x9c, 0xff);
        private static readonly Color ActionColour = new Color32(0xe8, 0xe9, 0xf0, 0xff);
        private static readonly Color ActionHover = new Color(1f, 1f, 1f, 0.1f);
        private static readonly Color ActionPress = new Color32(0x87, 0x45, 0x66, 0xff);
        private static readonly Color NoteColour = new Color32(0xd8, 0xda, 0xe4, 0xff);
        private static readonly Color NoteBadColour = new Color32(0xff, 0x8f, 0x8f, 0xff);

        /// <summary>One drawn row.</summary>
        private sealed class RowView
        {
            public Tech Tech;
            public int Index;
            public RectTransform Root;
            public Image Edge;
            public Image Back;
            public GameObject Points;
            public GameObject Actions;
            public CanvasGroup Group;
            public bool Current;
            public bool Hovered;
        }

        private static readonly List<RowView> rowViews = new List<RowView>();

        /// <summary>The row whose buttons stay shown (tapped or clicked); cleared by a tap outside the box.</summary>
        private static Tech selected;

        /// <summary>The row just moved: flashed with the rows it carried, and brought into view, when the rows are next drawn.</summary>
        private static Tech revealNext;

        // The drag in progress, if any.
        private static RowView dragRow;
        private static RectTransform lifted;
        private static Vector2 dragPointer;
        private static int dragGap = -1;
        private static Tech dragBlocker;
        private static bool suppressClick;
        private static bool swallowRightUp;
        private static int dragCancelFrame = -1;

        internal static bool Dragging => dragRow != null;

        // ---- Rows ------------------------------------------------------------------------------------

        private static void FillRows(ResearchScreen screen, PanelState state, float rowW)
        {
            RectTransform content = state.Scroll.Content;
            Tech current = Research.Instance.GetActiveResearch()?.tech;
            if (selected != null && !positions.ContainsKey(selected))
            {
                selected = null;
            }
            for (int i = 0; i < order.Count; i++)
            {
                Tech tech = order[i];
                RowView view = BuildRow(screen, content, tech, i, rowW, tech == current, interactive: true);
                OniKit.Ui.UiKit.Place(view.Root, 0f, i * RowPitch, rowW, RowHeight);
                rowViews.Add(view);
                ShowActions(view);
                if (revealNext != null && (tech == revealNext || carried.Contains(tech)))
                {
                    RowBlink.Play(view.Edge, RestEdge(view), Color.white, view.Back, view.Back.color, FlashBack);
                }
            }
            if (revealNext != null && positions.TryGetValue(revealNext, out int position))
            {
                int top = position - 1;
                foreach (Tech tech in carried)
                {
                    if (positions.TryGetValue(tech, out int p) && p - 1 < top)
                    {
                        top = p - 1;
                    }
                }
                state.Scroll.Reveal(top * RowPitch, (position - 1) * RowPitch + RowHeight);
            }
            revealNext = null;
            state.RowWidth = rowW;
            state.Driver.Wake();
        }

        private static RowView BuildRow(ResearchScreen screen, Transform parent, Tech tech, int index, float w, bool current, bool interactive)
        {
            RowView view = new RowView { Tech = tech, Index = index, Current = current };
            RectTransform row = OniKit.Ui.UiKit.Rect(parent, tech.Id);
            view.Root = row;
            view.Group = row.gameObject.AddComponent<CanvasGroup>();
            view.Edge = OniKit.Ui.UiKit.Image(row, Edge);
            view.Edge.color = RestEdge(view);
            RectTransform inner = OniKit.Ui.UiKit.Fill(row, "Back", 2f, 2f, 2f, 2f);
            view.Back = OniKit.Ui.UiKit.Image(inner, interactive ? RowColour : LiftedBack, null, interactive);
            float h = RowHeight - 4f;
            float iw = w - 4f;

            RectTransform square = OniKit.Ui.UiKit.Rect(inner, "Number");
            OniKit.Ui.UiKit.Place(square, 0f, 0f, 30f, h);
            OniKit.Ui.UiKit.Image(square, current ? CurrentNumber : NumberColour);
            LocText num = OniKit.Ui.UiKit.Text(square, "Text", (index + 1).ToString(), OniKit.Ui.UiText.Head(18, Color.white), TextAlignmentOptions.Center);
            OniKit.Ui.UiKit.Stretch(num.rectTransform);

            // Points, right to left; the row's buttons take their place.
            RectTransform points = OniKit.Ui.UiKit.Fill(inner, "Points");
            view.Points = points.gameObject;
            float x = iw - 8f;
            TechInstance techInstance = Research.Instance.GetTechInstance(tech.Id);
            List<ResearchType> types = Research.Instance.researchTypes.Types;
            TextStyleSetting pointsStyle = OniKit.Ui.UiText.Body(13, PointsColour);
            for (int i = types.Count - 1; i >= 0; i--)
            {
                ResearchType type = types[i];
                if (!tech.costsByResearchTypeID.TryGetValue(type.id, out float cost) || cost <= 0f)
                {
                    continue;
                }
                float done = techInstance != null && techInstance.progressInventory.PointsByTypeID.TryGetValue(type.id, out float p) ? p : 0f;
                string text = Mathf.FloorToInt(done) + "/" + Mathf.RoundToInt(cost);
                float tw = OniKit.Ui.UiText.Width(text, pointsStyle) + 2f;
                x -= tw;
                LocText pointsText = OniKit.Ui.UiKit.Text(points, "Points" + i, text, pointsStyle, TextAlignmentOptions.Left);
                OniKit.Ui.UiKit.Place(pointsText.rectTransform, x, 0f, tw, h);
                x -= 18f;
                OniKit.Ui.UiKit.Icon(points, "Type" + i, type.sprite, type.color, x, (h - 16f) / 2f, 16f);
                x -= 8f;
            }

            // The name fits beside the points and beside the buttons, on one line or, tightened, two.
            float nameRight = Mathf.Min(x, iw - 3f * ActionWidth - 8f);
            AddName(inner, OniKit.Ui.UiText.Plain(tech.Name), 40f, Mathf.Max(20f, nameRight - 40f), h);

            if (current && techInstance != null)
            {
                RectTransform track = OniKit.Ui.UiKit.Rect(inner, "Track");
                OniKit.Ui.UiKit.Place(track, 30f, h - 3f, iw - 30f, 3f);
                OniKit.Ui.UiKit.Image(track, TrackColour);
                RectTransform fill = OniKit.Ui.UiKit.Rect(track, "Fill");
                OniKit.Ui.UiKit.Place(fill, 0f, 0f, (iw - 30f) * Mathf.Clamp01(techInstance.GetTotalPercentageComplete()), 3f);
                OniKit.Ui.UiKit.Image(fill, Current);
            }

            if (!interactive)
            {
                view.Group.blocksRaycasts = false;
                return view;
            }

            RectTransform actions = OniKit.Ui.UiKit.Rect(inner, "Actions");
            OniKit.Ui.UiKit.Place(actions, iw - 3f * ActionWidth, 0f, 3f * ActionWidth, h);
            view.Actions = actions.gameObject;
            bool canRise = UpOneGap(index) >= 0;
            AddAction(actions, "Up", 0, UpSprite, ActionColour, 16f, MoveUpTooltip, canRise ? () => MoveFromPanel(tech, up: true) : (System.Action)null);
            AddAction(actions, "Top", 1, TopSprite, ActionColour, 16f, MoveTopTooltip, canRise ? () => MoveFromPanel(tech, up: false) : (System.Action)null);
            AddAction(actions, "Cancel", 2, Assets.GetSprite("cancel"), CrossColour, 14f, CancelRowTooltip, () => CancelFromPanel(tech));

            OniKit.Ui.UiKit.Tip(inner.gameObject, RowTooltip);
            OniKit.Ui.UiPointer pointer = inner.gameObject.AddComponent<OniKit.Ui.UiPointer>();
            pointer.Hovered = over =>
            {
                view.Hovered = over;
                ShowActions(view);
            };
            pointer.Down = e => suppressClick = false;
            pointer.Clicked = () =>
            {
                if (suppressClick)
                {
                    return;
                }
                try
                {
                    Select(tech);
                    screen.ZoomToTech(tech.Id);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("ResearchQueue.Panel.Zoom", e);
                }
            };
            pointer.BeginDrag = e => BeginRowDrag(view, e);
            pointer.Dragging = e => DragRow(view, e);
            pointer.EndDrag = e => EndRowDrag(view, e);
            return view;
        }

        /// <summary>The name in the heading font: 16 if it fits, else 15 or 14, else two lines at 13 (12 if need be).</summary>
        private static void AddName(RectTransform inner, string text, float x, float w, float h)
        {
            for (int size = 16; size >= 14; size--)
            {
                TextStyleSetting style = OniKit.Ui.UiText.Head(size, Color.white);
                if (OniKit.Ui.UiText.Width(text, style) <= w)
                {
                    LocText one = OniKit.Ui.UiKit.Text(inner, "Name", text, style, TextAlignmentOptions.Left);
                    OniKit.Ui.UiKit.Place(one.rectTransform, x, 0f, w, h);
                    return;
                }
            }
            LocText two = null;
            for (int size = 13; size >= 12; size--)
            {
                if (two != null)
                {
                    OniKit.Ui.UiKit.Destroy(two.transform);
                }
                two = OniKit.Ui.UiKit.Text(inner, "Name", text, OniKit.Ui.UiText.Head(size, Color.white), TextAlignmentOptions.Left, wrap: true);
                two.lineSpacing = -12f;
                OniKit.Ui.UiKit.Place(two.rectTransform, x, 0f, w, h);
                if (OniKit.Ui.UiText.WrappedHeight(two, w) <= h)
                {
                    break;
                }
            }
        }

        private static void AddAction(RectTransform parent, string name, int slot, Sprite sprite, Color tint, float size, string tooltip, System.Action action)
        {
            RectTransform button = OniKit.Ui.UiKit.Rect(parent, name);
            OniKit.Ui.UiKit.Place(button, slot * ActionWidth, 0f, ActionWidth, RowHeight - 4f);
            Image back = OniKit.Ui.UiKit.Image(button, Color.clear, null, true);
            OniKit.Ui.UiKit.Rule(button, "Line", 0f, 0f, 1f, RowHeight - 4f, PanelColour);
            Image icon = OniKit.Ui.UiKit.Icon(button, "Icon", sprite, action != null ? tint : OniKit.Ui.UiPalette.WithAlpha(tint, 0.3f),
                (ActionWidth - size) / 2f, (RowHeight - 4f - size) / 2f, size);
            icon.raycastTarget = false;
            OniKit.Ui.UiKit.Tip(button.gameObject, tooltip);
            OniKit.Ui.UiPointer pointer = button.gameObject.AddComponent<OniKit.Ui.UiPointer>();
            if (action == null)
            {
                // Swallows the click, so it does not centre the tree either.
                pointer.Click = e => { };
                return;
            }
            pointer.Hovered = over => back.color = over ? ActionHover : Color.clear;
            pointer.Down = e => back.color = ActionPress;
            pointer.Exit = e => back.color = Color.clear;
            pointer.Clicked = () =>
            {
                back.color = Color.clear;
                action();
            };
        }

        private static Color RestEdge(RowView view)
        {
            if (view.Current)
            {
                return Current;
            }
            return view.Tech == selected ? SelectedEdge : Edge;
        }

        private static void ShowActions(RowView view)
        {
            if (view.Actions == null)
            {
                return;
            }
            bool show = !Dragging && (view.Hovered || view.Tech == selected);
            view.Back.color = show ? RowHoverColour : RowColour;
            view.Actions.SetActive(show);
            view.Points.SetActive(!show);
        }

        private static void Select(Tech tech)
        {
            selected = tech;
            foreach (RowView view in rowViews)
            {
                if (dragBlocker != view.Tech)
                {
                    view.Edge.color = RestEdge(view);
                }
                ShowActions(view);
            }
            panel?.Driver.Wake();
        }

        private static void ClearSelection()
        {
            if (selected != null)
            {
                Select(null);
            }
        }

        // ---- Buttons ---------------------------------------------------------------------------------

        private static void MoveFromPanel(Tech tech, bool up)
        {
            try
            {
                if (Dragging || !positions.TryGetValue(tech, out int position))
                {
                    return;
                }
                int gap = up ? UpOneGap(position - 1) : 0;
                if (gap >= 0)
                {
                    ApplyMove(tech, gap);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.Panel.Move", e);
            }
        }

        private static void CancelFromPanel(Tech tech)
        {
            try
            {
                if (!Dragging)
                {
                    Cancel(tech);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.Panel.Cancel", e);
            }
        }

        /// <summary>Moves a row into a gap and says what happened in the header; the rows are redrawn by the move.</summary>
        private static void ApplyMove(Tech tech, int gap)
        {
            // Set first: the move redraws the rows.
            revealNext = tech;
            MoveResult result = Move(tech, gap, out Tech blocker);
            revealNext = null;
            if (result == MoveResult.Refused)
            {
                ShowNote(string.Format(NeedsItNote, OniKit.Ui.UiText.Plain(blocker.Name)), bad: true);
                foreach (RowView view in rowViews)
                {
                    if (view.Tech == blocker)
                    {
                        RowBlink.Play(view.Edge, RestEdge(view), BlockedEdge, null, RowColour, RowColour);
                    }
                }
                return;
            }
            if (result != MoveResult.Moved)
            {
                return;
            }
            ShowNote(carried.Count > 0 ? string.Format(NeededFirstNote, carried.Count) : null, bad: false);
        }

        // ---- Drag ------------------------------------------------------------------------------------

        private static void BeginRowDrag(RowView view, PointerEventData e)
        {
            suppressClick = true;
            if (Dragging || panel == null || e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            dragRow = view;
            dragGap = -1;
            dragBlocker = null;
            view.Group.alpha = 0.35f;
            foreach (RowView other in rowViews)
            {
                ShowActions(other);
            }
            lifted = BuildRow(null, panel.Scroll.Viewport, view.Tech, view.Index, panel.RowWidth, view.Current, interactive: false).Root;
            lifted.GetComponent<CanvasGroup>().alpha = 0.9f;
            panel.DropLine.SetAsLastSibling();
            dragPointer = e.position;
            UpdateDrag();
            panel.Driver.Wake();
        }

        private static void DragRow(RowView view, PointerEventData e)
        {
            if (dragRow != view)
            {
                return;
            }
            dragPointer = e.position;
            UpdateDrag();
        }

        private static void EndRowDrag(RowView view, PointerEventData e)
        {
            if (dragRow != view)
            {
                return;
            }
            try
            {
                dragPointer = e.position;
                UpdateDrag();
                int gap = dragGap;
                Tech tech = view.Tech;
                EndDragVisuals();
                ApplyMove(tech, gap);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("ResearchQueue.Panel.Drop", ex);
            }
        }

        /// <summary>Puts a dragged row back without moving anything (Esc, right-click, the rows redrawn).</summary>
        internal static void CancelDrag()
        {
            if (!Dragging)
            {
                return;
            }
            dragCancelFrame = Time.frameCount;
            EndDragVisuals();
            ShowNote(null, bad: false);
        }

        internal static bool DragCancelledThisFrame => dragCancelFrame == Time.frameCount;

        /// <summary>Esc or a right-click during a drag: the drag ends, and the key's release must not close the screen.</summary>
        internal static void CancelDragByKey(bool rightClick)
        {
            if (rightClick)
            {
                swallowRightUp = true;
            }
            CancelDrag();
        }

        private static void EndDragVisuals()
        {
            RowView view = dragRow;
            dragRow = null;
            Tech blocker = dragBlocker;
            dragBlocker = null;
            if (lifted != null)
            {
                OniKit.Ui.UiKit.Destroy(lifted);
                lifted = null;
            }
            if (panel != null && panel.DropLine != null)
            {
                panel.DropLine.gameObject.SetActive(false);
            }
            foreach (RowView other in rowViews)
            {
                if (other == view && other.Group != null)
                {
                    other.Group.alpha = 1f;
                }
                if (other.Tech == blocker && other.Edge != null)
                {
                    other.Edge.color = RestEdge(other);
                }
                ShowActions(other);
            }
        }

        /// <summary>Places the lifted row and the drop line for the pointer, and marks a refused place.</summary>
        private static void UpdateDrag()
        {
            if (!Dragging || panel == null)
            {
                return;
            }
            OniKit.Ui.UiScroll scroll = panel.Scroll;
            float viewY = -OniKit.Ui.UiKit.Local(scroll.Viewport, dragPointer).y;
            float viewH = scroll.ViewHeight;
            // The lifted row hangs just under the pointer, so the line above it stays in sight.
            float liftY = Mathf.Clamp(viewY + 5f, -6f, viewH - RowHeight + 6f);
            OniKit.Ui.UiKit.Place(lifted, LiftShift, liftY, panel.RowWidth, RowHeight);

            float contentY = viewY + scroll.Offset;
            int gap = Mathf.Clamp(Mathf.RoundToInt((contentY + RowGap / 2f) / RowPitch), 0, order.Count);
            Tech blocker = null;
            int from = dragRow.Index;
            for (int i = from + 1; i < gap; i++)
            {
                if (Requires(order[i], dragRow.Tech))
                {
                    blocker = order[i];
                    break;
                }
            }
            if (gap != dragGap || blocker != dragBlocker)
            {
                foreach (RowView view in rowViews)
                {
                    if (view.Tech == dragBlocker && view.Tech != blocker)
                    {
                        view.Edge.color = RestEdge(view);
                    }
                    else if (view.Tech == blocker)
                    {
                        view.Edge.color = BlockedEdge;
                    }
                }
                if (blocker != null)
                {
                    ShowNote(string.Format(NeedsItNote, OniKit.Ui.UiText.Plain(blocker.Name)), bad: true, hold: true);
                }
                else if (dragBlocker != null)
                {
                    ShowNote(null, bad: false);
                }
                dragGap = gap;
                dragBlocker = blocker;
            }
            float lineY = Mathf.Clamp(gap * RowPitch - RowGap / 2f - 2f - scroll.Offset, 0f, viewH - 4f);
            RectTransform line = panel.DropLine;
            OniKit.Ui.UiKit.Place(line, 0f, lineY, panel.RowWidth, 4f);
            line.GetComponent<Image>().color = blocker != null ? BlockedEdge : Color.white;
            line.GetChild(0).GetComponent<Image>().color = blocker != null ? BlockedEdge : Color.white;
            line.gameObject.SetActive(true);
        }

        /// <summary>A frame of a drag: scrolls while the pointer is near the list's top or bottom edge.</summary>
        internal static void DragTick()
        {
            if (!Dragging || panel == null)
            {
                return;
            }
            OniKit.Ui.UiScroll scroll = panel.Scroll;
            float viewY = -OniKit.Ui.UiKit.Local(scroll.Viewport, dragPointer).y;
            float step = 0f;
            if (viewY < EdgeZone)
            {
                step = -EdgeSpeed * Mathf.Clamp01((EdgeZone - viewY) / EdgeZone);
            }
            else if (viewY > scroll.ViewHeight - EdgeZone)
            {
                step = EdgeSpeed * Mathf.Clamp01((viewY - scroll.ViewHeight + EdgeZone) / EdgeZone);
            }
            if (step != 0f)
            {
                float before = scroll.Offset;
                scroll.SetOffset(before + step * Time.unscaledDeltaTime);
                if (scroll.Offset != before)
                {
                    UpdateDrag();
                }
            }
        }

        // ---- Header note -----------------------------------------------------------------------------

        /// <summary>Shows a short note beside the box's title for a few seconds (null clears it); held notes stay until replaced.</summary>
        private static void ShowNote(string text, bool bad, bool hold = false)
        {
            if (panel == null || panel.Note == null)
            {
                return;
            }
            LocText note = panel.Note;
            if (string.IsNullOrEmpty(text))
            {
                note.gameObject.SetActive(false);
                panel.Driver.NoteUntil = 0f;
                return;
            }
            float w = note.rectTransform.sizeDelta.x;
            int size = 13;
            while (size > 10 && OniKit.Ui.UiText.Width(text, OniKit.Ui.UiText.Body(size, NoteColour)) > w)
            {
                size--;
            }
            note.fontSize = size;
            note.color = bad ? NoteBadColour : NoteColour;
            OniKit.Ui.UiKit.SetText(note, text);
            note.gameObject.SetActive(true);
            panel.Driver.NoteUntil = hold ? float.MaxValue : Time.unscaledTime + NoteSeconds;
            panel.Driver.Wake();
        }

        /// <summary>A frame with a note shown: hides it when its time is up, or once a held note's drag is over.</summary>
        internal static bool NoteTick(float until)
        {
            if (until == float.MaxValue && !Dragging)
            {
                panel.Driver.NoteUntil = Time.unscaledTime + NoteSeconds;
                return true;
            }
            if (Time.unscaledTime < until)
            {
                return true;
            }
            ShowNote(null, bad: false);
            return false;
        }

        /// <summary>A click or tap outside the box clears the selection.</summary>
        internal static bool SelectionTick()
        {
            if (selected == null)
            {
                return false;
            }
            if ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) && panel != null
                && !OniKit.Ui.UiKit.Contains(panel.Panel, Input.mousePosition))
            {
                ClearSelection();
                return false;
            }
            return true;
        }

        // ---- Glyphs ----------------------------------------------------------------------------------

        // Chevrons as in the mock-up: stroke 2.2 of a 16-unit box, square ends, mitred tip.
        private static Sprite UpSprite => OniKit.Ui.UiGlyphs.Make("GravitasToolkitResearchUp", p => Chevron(p, 0f), 64);

        private static Sprite TopSprite => OniKit.Ui.UiGlyphs.Make("GravitasToolkitResearchTop", p =>
        {
            Chevron(p, -2.5f);
            Chevron(p, 2.5f);
        }, 64);

        /// <summary>An upward chevron, tip at (8, 6 + dy), ends at (3.5, 10.5 + dy) and (12.5, 10.5 + dy), as two filled arms.</summary>
        private static void Chevron(OniKit.Ui.UiGlyphs.Painter p, float dy)
        {
            // Half the stroke along the 45° diagonals, and the mitre's reach at the tip.
            const float d = 1.1f * 0.70710678f;
            const float m = 1.1f * 1.41421356f;
            p.Fill(new[] { 3.5f - 2f * d, 10.5f + dy, 8f, 6f + dy - m, 8f, 6f + dy + m, 3.5f, 10.5f + dy + 2f * d });
            p.Fill(new[] { 8f, 6f + dy - m, 12.5f + 2f * d, 10.5f + dy, 12.5f, 10.5f + dy + 2f * d, 8f, 6f + dy + m });
        }
    }

    /// <summary>
    /// Wakes for a frame loop only while the Queue box has something live: a drag (edge scrolling, Esc and right-click), a
    /// header note waiting to clear, or a selected row (a click elsewhere clears it). Otherwise disabled.
    /// </summary>
    internal sealed class ResearchQueueBoxDriver : MonoBehaviour
    {
        public float NoteUntil;

        public void Wake()
        {
            if (!enabled)
            {
                enabled = true;
            }
        }

        private void Update()
        {
            try
            {
                bool live = false;
                if (ResearchQueue.Dragging)
                {
                    if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
                    {
                        ResearchQueue.CancelDragByKey(Input.GetMouseButtonDown(1));
                    }
                    else
                    {
                        ResearchQueue.DragTick();
                    }
                    live = true;
                }
                if (NoteUntil > 0f)
                {
                    live |= ResearchQueue.NoteTick(NoteUntil);
                }
                live |= ResearchQueue.SelectionTick();
                if (!live)
                {
                    enabled = false;
                }
            }
            catch (Exception e)
            {
                enabled = false;
                Log.WarnOnce("ResearchQueue.Panel.Driver", e);
            }
        }

        private void OnDisable()
        {
            ResearchQueue.CancelDrag();
        }
    }

    /// <summary>
    /// A row's outline blinks (twice, over 1.5 s) from <c>peak</c> back to its resting colour, and its background fades
    /// from its own peak. Runs only while blinking.
    /// </summary>
    internal sealed class RowBlink : MonoBehaviour
    {
        private const float Duration = 1.5f;
        private Image edge;
        private Image back;
        private Color edgeRest;
        private Color edgePeak;
        private Color backRest;
        private Color backPeak;
        private float start;

        public static void Play(Image edge, Color edgeRest, Color edgePeak, Image back, Color backRest, Color backPeak)
        {
            if (edge == null)
            {
                return;
            }
            RowBlink blink = edge.gameObject.GetComponent<RowBlink>() ?? edge.gameObject.AddComponent<RowBlink>();
            blink.edge = edge;
            blink.back = back;
            blink.edgeRest = edgeRest;
            blink.edgePeak = edgePeak;
            blink.backRest = backRest;
            blink.backPeak = backPeak;
            blink.start = Time.unscaledTime;
            blink.enabled = true;
            blink.Update();
        }

        private void Update()
        {
            float t = (Time.unscaledTime - start) / Duration;
            if (edge == null || t >= 1f)
            {
                if (edge != null)
                {
                    edge.color = edgeRest;
                }
                if (back != null)
                {
                    back.color = backRest;
                }
                enabled = false;
                return;
            }
            // On at 0, 30 % and 60 %, off (at rest) at 15 % and 45 %, then easing back to rest.
            Color dark = edgeRest;
            if (t < 0.6f)
            {
                float phase = t / 0.15f;
                int step = Mathf.FloorToInt(phase);
                float k = phase - step;
                edge.color = step % 2 == 0 ? Color.Lerp(edgePeak, dark, k) : Color.Lerp(dark, edgePeak, k);
            }
            else
            {
                edge.color = Color.Lerp(edgePeak, edgeRest, (t - 0.6f) / 0.4f);
            }
            if (back != null)
            {
                back.color = Color.Lerp(backPeak, backRest, t < 0.6f ? 0f : (t - 0.6f) / 0.4f);
            }
        }
    }
}
