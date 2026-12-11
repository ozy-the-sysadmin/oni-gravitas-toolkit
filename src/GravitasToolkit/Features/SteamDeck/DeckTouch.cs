using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// A finger's touch while the game is in controller mode. The game hands the pointer back to the mouse's module only
    /// when the mouse moves, and the event system skips the frame it changes modules on: a press landing on that frame, or
    /// while the controller's module is still on, never reaches the interface (no tap, no drag). Such a press switches the
    /// game to mouse mode and is replayed to the mouse's module on the first frame it runs, through its input override; a
    /// release that came before is replayed with it.
    /// </summary>
    internal static class DeckTouch
    {
        private static StandaloneInputModule module;
        private static ReplayInput replay;

        public static void Tick()
        {
            if (replay != null && replay.Armed && Input.GetMouseButtonUp(0))
            {
                replay.ReleasedEarly = true;
            }
            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || events.currentInputModule is StandaloneInputModule)
            {
                return;
            }
            if (module == null)
            {
                module = events.GetComponent<StandaloneInputModule>();
                if (module == null)
                {
                    InputModuleSwitch modes = Object.FindAnyObjectByType<InputModuleSwitch>();
                    module = modes != null ? modes.standaloneInput : null;
                }
                if (module == null)
                {
                    return;
                }
                replay = module.GetComponent<ReplayInput>() ?? module.gameObject.AddComponent<ReplayInput>();
                module.inputOverride = replay;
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

        public static void Forget()
        {
            if (replay != null)
            {
                replay.Armed = false;
            }
            module = null;
            replay = null;
        }

        /// <summary>The mouse module's input: the real one, plus one replayed press of the left button.</summary>
        private sealed class ReplayInput : BaseInput
        {
            /// <summary>A press not taken within these frames is dropped, never replayed onto a later one.</summary>
            private const int KeepFrames = 10;
            public bool Armed;
            public int ArmedFrame;
            public bool ReleasedEarly;
            private bool releaseNext;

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
