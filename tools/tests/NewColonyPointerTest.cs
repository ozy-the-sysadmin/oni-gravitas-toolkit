// New colony window: real pointer paths without the OS mouse. Sends UGUI pointer events in-process (ExecuteEvents, the
// same calls the EventSystem makes) to the count chip and its sliders and Apply, a POI capacity slider and a starmap object,
// and checks the values, the undo steps, the folding, the cursor and that the window never changes size. Needs the window
// open (NewColonyUiTest "open").
// arg: ';'-separated steps: radius (the three count sliders and Apply), map, poi, cursorpng:<dir> (writes the grabbing hand to <dir>\grab.png to look at).
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using OniKit.Ui;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class NewColonyPointerTest
    {
        private static NcWindow Win => NcWindow.Current;

        private static readonly Vector3[] corners = new Vector3[4];

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("NewColonyPointer " + arg, output);
            if (!r.Require(Win != null, "window open"))
            {
                r.Summary();
                yield break;
            }
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                r.Info("> " + step);
                IEnumerator body = null;
                switch (name)
                {
                    case "radius": body = Radius(r); break;
                    case "map": body = Map(r); break;
                    case "poi": body = Poi(r); break;
                    case "cursorpng":
                        File.WriteAllBytes(Path.Combine(rest, "grab.png"), NcCursor.Grab.EncodeToPNG());
                        r.Check(NcCursor.Grab.isReadable && NcCursor.Grab.width == 32, "grab cursor 32 px, readable");
                        break;
                    default: r.Check(false, "unknown step " + name); break;
                }
                if (body != null)
                {
                    yield return body;
                }
            }
            r.Summary();
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            return new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
        }

        private static PointerEventData Press(GameObject go, Vector2 at)
        {
            PointerEventData e = new PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = at,
                pressPosition = at,
                pointerPress = go,
                rawPointerPress = go,
                pointerDrag = go,
            };
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerDownHandler);
            return e;
        }

        private static IEnumerator Slide(Report r, UiSlider slider, string what, float fromT, float toT, Func<int> read)
        {
            RectTransform window = (RectTransform)Win.transform.Find("Stage/Window");
            Rect before = ScreenRect(window);
            RectTransform rail = (RectTransform)slider.transform.Find("Rail");
            Rect railRect = ScreenRect(rail);
            float y = railRect.center.y;
            int start = read();
            int steps = Win.History.UndoCount;
            GameObject go = slider.gameObject;
            PointerEventData e = Press(go, new Vector2(railRect.xMin + railRect.width * fromT, y));
            ExecuteEvents.Execute(go, e, ExecuteEvents.beginDragHandler);
            e.dragging = true;
            int seen = 0;
            int last = read();
            for (int i = 1; i <= 12; i++)
            {
                e.position = new Vector2(railRect.xMin + railRect.width * Mathf.Lerp(fromT, toT, i / 12f), y);
                ExecuteEvents.Execute(go, e, ExecuteEvents.dragHandler);
                yield return null;
                if (read() != last)
                {
                    seen++;
                    last = read();
                }
                r.Check(go != null, what + ": slider alive mid-drag (step " + i + ")");
                if (go == null)
                {
                    yield break;
                }
            }
            ExecuteEvents.Execute(go, e, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerUpHandler);
            yield return null;
            Rect after = ScreenRect(window);
            r.Check(seen >= 2, what + ": value follows the pointer while dragging", "changes seen " + seen + ", " + start + " -> " + read());
            r.Check(read() != start, what + ": value changed");
            r.Check(Mathf.Abs(before.width - after.width) < 0.5f && Mathf.Abs(before.height - after.height) < 0.5f
                && Mathf.Abs(before.x - after.x) < 0.5f && Mathf.Abs(before.y - after.y) < 0.5f, what + ": window size and place unchanged", before + " -> " + after);
            r.Info(what + ": undo steps " + steps + " -> " + Win.History.UndoCount);
        }

        private static IEnumerator Radius(Report r)
        {
            if (!DlcManager.FeatureClusterSpaceEnabled())
            {
                r.Info("base game: no radius");
                yield break;
            }
            int steps = Win.History.UndoCount;
            int radius = Win.Setup.Radius;
            int asteroids = Win.Setup.Asteroids.Count;
            int pois = Win.Service.MapPoiCount(Win.Setup);
            NcCounts counts = Win.Counts;
            GameObject chip = counts.gameObject;
            PointerEventData hover = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = ScreenRect((RectTransform)chip.transform).center };
            r.Check(!counts.Expanded, "count chip folded at first");
            ExecuteEvents.Execute(chip, hover, ExecuteEvents.pointerEnterHandler);
            yield return null;
            r.Check(counts.Expanded, "the pointer over the chip unfolds the sliders");
            yield return Slide(r, counts.Slider("radius"), "radius", 0.3f, 0.9f, () => counts.PendingOf("radius"));
            yield return Slide(r, counts.Slider("asteroids"), "asteroids", 0.05f, 0.2f, () => counts.PendingOf("asteroids"));
            yield return Slide(r, counts.Slider("pois"), "points of interest", 0.05f, 0.3f, () => counts.PendingOf("pois"));
            r.Equal(radius, Win.Setup.Radius, "dragging changes nothing before Apply");
            r.Equal(steps, Win.History.UndoCount, "no undo step before Apply");
            int wantRadius = counts.PendingOf("radius");
            int wantAsteroids = counts.PendingOf("asteroids");
            int wantPois = counts.PendingOf("pois");
            GameObject apply = counts.ApplyButton.gameObject;
            PointerEventData click = Press(apply, ScreenRect((RectTransform)apply.transform).center);
            ExecuteEvents.Execute(apply, click, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(apply, click, ExecuteEvents.pointerClickHandler);
            yield return null;
            r.Equal(steps + 1, Win.History.UndoCount, "Apply is one undo step");
            r.Equal(wantRadius, Win.Setup.Radius, "Apply: the radius");
            r.Equal(wantAsteroids, Win.Setup.Asteroids.Count, "Apply: the asteroids");
            r.Equal(wantPois, Win.Service.MapPoiCount(Win.Setup), "Apply: the points of interest");
            r.Equal(ColonyStarmap.HexCount(Win.Setup.Radius), Win.Map.VisibleHexes, "map drawn at the new radius");
            ExecuteEvents.Execute(chip, hover, ExecuteEvents.pointerExitHandler);
            // The background game runs at a few frames a second: a frame may already be past the fold delay.
            r.Check(counts.Expanded, "still open right after the pointer leaves");
            float until = Time.unscaledTime + 1f;
            while (counts.Expanded && Time.unscaledTime < until)
            {
                yield return null;
            }
            r.Check(!counts.Expanded, "folds a moment after the pointer leaves");
            // A value left waiting is applied when the panel folds.
            ExecuteEvents.Execute(chip, hover, ExecuteEvents.pointerEnterHandler);
            yield return null;
            yield return Slide(r, counts.Slider("pois"), "points of interest again", 0.3f, 0.1f, () => counts.PendingOf("pois"));
            int waiting = counts.PendingOf("pois");
            ExecuteEvents.Execute(chip, hover, ExecuteEvents.pointerExitHandler);
            until = Time.unscaledTime + 1f;
            while (counts.Expanded && Time.unscaledTime < until)
            {
                yield return null;
            }
            r.Equal(waiting, Win.Service.MapPoiCount(Win.Setup), "folding applied the waiting value");
            r.Equal(steps + 2, Win.History.UndoCount, "as one more undo step");
            Win.Undo();
            Win.Undo();
            r.Equal(radius, Win.Setup.Radius, "undo restores the radius");
            r.Equal(asteroids, Win.Setup.Asteroids.Count, "undo restores the asteroids");
            r.Equal(pois, Win.Service.MapPoiCount(Win.Setup), "undo restores the points of interest");
        }

        private static IEnumerator Poi(Report r)
        {
            int harvest = Win.Setup.Pois.FindIndex(p => NewColonyFeature.Service.PoiType(p.Type)?.IsHarvestable == true);
            if (!r.Require(harvest >= 0, "a harvestable point of interest"))
            {
                yield break;
            }
            Win.OpenPoi(harvest);
            yield return Kit.Frames(2);
            UiSlider capacity = Win.Panels.CapacitySlider;
            if (r.Require(capacity != null, "capacity slider"))
            {
                RectTransform modal = (RectTransform)Win.Modal.Body;
                Rect before = ScreenRect(modal);
                yield return Slide(r, capacity, "capacity", 0.2f, 0.95f, () => capacity.Value);
                r.Check(ScreenRect(modal).size == before.size, "modal body size unchanged by the drag");
            }
            Win.Modal.Buttons[NcText.Cancel].Press();
        }

        private static IEnumerator Map(Report r)
        {
            if (!DlcManager.FeatureClusterSpaceEnabled())
            {
                r.Info("base game: no starmap");
                yield break;
            }
            int i = Win.Setup.Asteroids.FindIndex(a => !a.IsStart);
            NcMapItem item = Win.Map.Item(false, i);
            HexPos? free = NewColonyFeature.Service.NearestFreeHex(Win.Setup, new HexPos(1, 1));
            if (!r.Require(item != null && free.HasValue, "an outer asteroid on the map and a free hex"))
            {
                yield break;
            }
            Vector2 from = ScreenRect((RectTransform)item.transform).center;
            Vector3 world = Win.Map.hexLayer.TransformPoint(Win.Map.Centre(free.Value));
            Vector2 to = RectTransformUtility.WorldToScreenPoint(Win.Cam, world);
            GameObject go = item.gameObject;
            PointerEventData e = Press(go, from);
            r.Equal(1, Win.CursorState, "pointing hand over the object");
            ExecuteEvents.Execute(go, e, ExecuteEvents.beginDragHandler);
            e.dragging = true;
            r.Check(Win.Map.Dragging, "drag started");
            r.Equal(2, Win.CursorState, "grabbing hand while dragging");
            for (int k = 1; k <= 10; k++)
            {
                e.position = Vector2.Lerp(from, to, k / 10f);
                ExecuteEvents.Execute(go, e, ExecuteEvents.dragHandler);
                yield return null;
            }
            r.Check(Win.Map.ghost.gameObject.activeSelf, "ghost follows");
            ExecuteEvents.Execute(go, e, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerUpHandler);
            yield return null;
            r.Check(Win.Setup.Asteroids[i].Hex == free.Value && Win.Setup.Asteroids[i].Pinned, "dropped on the free hex", Win.Setup.Asteroids[i].Hex + " want " + free.Value);
            r.Check(Win.CursorState != 2, "grabbing hand gone after the drop", Win.CursorState.ToString());
            ExecuteEvents.Execute(Win.Map.Item(false, i)?.gameObject ?? go, e, ExecuteEvents.pointerExitHandler);
            Win.Undo();
        }
    }
}
