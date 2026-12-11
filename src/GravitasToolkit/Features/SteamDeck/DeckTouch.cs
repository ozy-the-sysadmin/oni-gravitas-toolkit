using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// A finger's touch while the game is in controller mode. The game hands the pointer back to the mouse's module only
    /// when the mouse moves, and the event system skips the frame it changes modules on: a press landing on that frame, or
    /// while the controller's module is still on, never reaches the interface (no tap, no drag). Such a press switches the
    /// game to mouse mode and is replayed to the mouse's module on the first frame it runs, through its input override; a
    /// release that came before is replayed with it. A press just beside a button (within 30 px at 800 px high) is moved
    /// onto it for the interface, from press to release.
    /// </summary>
    internal static class DeckTouch
    {
        private static StandaloneInputModule module;
        private static ReplayInput replay;

        /// <summary>The press now down (or just released) was moved onto a button near it: it is the button's, not the world's.</summary>
        public static bool Snapped => replay != null && replay.Shift() != Vector2.zero;

        /// <summary>Where the interface sees the pointer: the mouse, moved onto the button a near miss went to.</summary>
        public static Vector2 Pointer => (Vector2)Input.mousePosition + (replay != null ? replay.Shift() : Vector2.zero);

        public static void Tick()
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || !Install(events))
            {
                return;
            }
            if (replay.Armed && Input.GetMouseButtonUp(0))
            {
                replay.ReleasedEarly = true;
            }
            if (!Input.GetMouseButtonDown(0) || events.currentInputModule is StandaloneInputModule)
            {
                return;
            }
            if (KInputManager.currentControllerIsGamepad)
            {
                KInputManager.currentControllerIsGamepad = false;
                KInputManager.InputChange.Invoke();
            }
            DeckInputLog.Note("touch replay armed (module " + events.currentInputModule?.GetType().Name + ")");
            replay.Armed = true;
            replay.ArmedFrame = Time.frameCount;
            replay.ReleasedEarly = false;
        }

        /// <summary>The mouse module's input override, put in place once per event system.</summary>
        private static bool Install(UnityEngine.EventSystems.EventSystem events)
        {
            if (module != null && replay != null)
            {
                return true;
            }
            module = events.GetComponent<StandaloneInputModule>();
            if (module == null)
            {
                InputModuleSwitch modes = Object.FindAnyObjectByType<InputModuleSwitch>();
                module = modes != null ? modes.standaloneInput : null;
            }
            if (module == null)
            {
                return false;
            }
            replay = module.GetComponent<ReplayInput>() ?? module.gameObject.AddComponent<ReplayInput>();
            module.inputOverride = replay;
            return true;
        }

        public static void Forget()
        {
            if (replay != null)
            {
                replay.Armed = false;
            }
            module = null;
            replay = null;
        }

        // ---- Near misses ----

        /// <summary>How far from a button a press still counts as on it, in pixels at 800 px of screen height.</summary>
        private const float Reach = 30f;
        private static readonly float[] Rings = { 8f, 16f, 23f, 30f };
        private static readonly List<RaycastResult> hits = new List<RaycastResult>();
        private static PointerEventData probe;
        private static UnityEngine.EventSystems.EventSystem probeSystem;

        /// <summary>
        /// A press on nothing a finger can press (the world, a window's background) goes to the nearest button within
        /// <see cref="Reach"/>: the offset to a point on it, or zero. A big finger's tap lands its centre a little off.
        /// </summary>
        private static Vector2 NearMiss(Vector2 at)
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || !Options.Instance.SteamDeckTouch)
            {
                return Vector2.zero;
            }
            if (Pressable(events, at) != null)
            {
                return Vector2.zero;
            }
            float scale = Screen.height / 800f;
            foreach (float ring in Rings)
            {
                int points = ring < 12f ? 8 : 16;
                for (int i = 0; i < points; i++)
                {
                    float angle = i * Mathf.PI * 2f / points;
                    Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ring * scale;
                    GameObject target = Pressable(events, at + offset);
                    if (target != null)
                    {
                        DeckInputLog.Note("tap moved by (" + offset.x.ToString("0") + ", " + offset.y.ToString("0") + ") onto " + target.name);
                        return offset;
                    }
                }
            }
            return Vector2.zero;
        }

        /// <summary>The topmost object at <paramref name="at"/> that takes a click or a press, or null.</summary>
        private static GameObject Pressable(UnityEngine.EventSystems.EventSystem events, Vector2 at)
        {
            if (probe == null || probeSystem != events)
            {
                probe = new PointerEventData(events);
                probeSystem = events;
            }
            probe.position = at;
            hits.Clear();
            events.RaycastAll(probe, hits);
            if (hits.Count == 0)
            {
                return null;
            }
            GameObject top = hits[0].gameObject;
            return ExecuteEvents.GetEventHandler<IPointerClickHandler>(top) ?? ExecuteEvents.GetEventHandler<IPointerDownHandler>(top);
        }

        /// <summary>The mouse module's input: the real one, plus one replayed press of the left button, and a near miss moved onto its button.</summary>
        private sealed class ReplayInput : BaseInput
        {
            /// <summary>A press not taken within these frames is dropped, never replayed onto a later one.</summary>
            private const int KeepFrames = 10;
            public bool Armed;
            public int ArmedFrame;
            public bool ReleasedEarly;
            private bool releaseNext;
            private Vector2 shift;
            private int shiftFrame = -1;
            private bool clearNext;

            public override Vector2 mousePosition => base.mousePosition + Shift();

            /// <summary>
            /// The offset of this press, worked out on its first frame and kept until the frame after its release, so the
            /// press, the drag and the release all land on the same button.
            /// </summary>
            public Vector2 Shift()
            {
                int frame = Time.frameCount;
                if (frame == shiftFrame)
                {
                    return shift;
                }
                shiftFrame = frame;
                if (clearNext)
                {
                    clearNext = false;
                    shift = Vector2.zero;
                }
                if (SteamDeck.Serves && (Input.GetMouseButtonDown(0) || Armed))
                {
                    shift = NearMiss(base.mousePosition);
                }
                else if (!Input.GetMouseButton(0))
                {
                    clearNext = true;
                    if (!Input.GetMouseButtonUp(0) && !releaseNext)
                    {
                        shift = Vector2.zero;
                    }
                }
                return shift;
            }

            public override bool GetMouseButtonDown(int button)
            {
                bool real = base.GetMouseButtonDown(button);
                if (button != 0 || !Armed)
                {
                    return real;
                }
                Armed = false;
                if (Time.frameCount - ArmedFrame > KeepFrames)
                {
                    ReleasedEarly = false;
                    DeckInputLog.Note("touch replay dropped: too late");
                    return real;
                }
                DeckInputLog.Note("touch replayed" + (ReleasedEarly ? " with its release" : ""));
                releaseNext = ReleasedEarly;
                ReleasedEarly = false;
                return true;
            }

            public override bool GetMouseButtonUp(int button)
            {
                bool real = base.GetMouseButtonUp(button);
                if (button != 0 || !releaseNext)
                {
                    return real;
                }
                releaseNext = false;
                return true;
            }
        }
    }
}
