using System;
using System.IO;
using System.Text;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// With <c>SteamDeckInputLog</c> on, one line per input event in <c>mods/config/GravitasToolkit/deck-input.log</c>
    /// (the previous 4 MB moved to <c>deck-input.old.log</c>): mouse and touch presses with what is under them, the first move
    /// after a still pointer, the game's switches between controller and mouse mode and what caused them (the Steam Input
    /// action that was active), the event system's module, the cursor's visibility, the pad's actions as the mod sees them,
    /// the wheels and panels opening and closing, and the presses the HUD's own controls receive. For reading a problem
    /// that happens on a real Deck. Written once a second; nothing is read or done while it is off.
    /// </summary>
    internal static class DeckInputLog
    {
        private const long MaxBytes = 4L * 1024 * 1024;
        private const float StillSeconds = 0.3f;

        private static StreamWriter writer;
        private static readonly StringBuilder line = new StringBuilder(256);
        private static float nextFlush;
        private static bool lastGamepad;
        private static bool lastVisible;
        private static string lastModule;
        private static object lastMode;
        private static Vector3 lastMouse;
        private static float lastMoveAt;
        private static bool started;

        public static bool On => SteamDeck.Serves && Options.Instance.SteamDeckInputLog;

        /// <summary>Each frame, before the mod's own input handling.</summary>
        public static void Tick()
        {
            if (!On)
            {
                Close();
                return;
            }
            if (!started)
            {
                started = true;
                Write("log started: screen " + Screen.width + "x" + Screen.height + ", gamepad " + KInputManager.currentControllerIsGamepad
                    + ", module " + ModuleName());
                lastGamepad = KInputManager.currentControllerIsGamepad;
                lastVisible = Cursor.visible;
                lastModule = ModuleName();
                lastMode = DeckInput.Mode;
                lastMouse = Input.mousePosition;
            }
            Vector3 mouse = Input.mousePosition;
            if (mouse != lastMouse)
            {
                if (Time.unscaledTime - lastMoveAt > StillSeconds)
                {
                    Write("mouse moves from " + Pos(lastMouse) + " to " + Pos(mouse));
                }
                lastMoveAt = Time.unscaledTime;
                lastMouse = mouse;
            }
            for (int b = 0; b < 2; b++)
            {
                if (Input.GetMouseButtonDown(b))
                {
                    Write("mouse " + (b == 0 ? "left" : "right") + " down at " + Pos(mouse) + " on " + Under(mouse));
                }
                if (Input.GetMouseButtonUp(b))
                {
                    Write("mouse " + (b == 0 ? "left" : "right") + " up at " + Pos(mouse));
                }
            }
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began || touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        Write("touch " + touch.fingerId + " " + touch.phase + " at " + Pos(touch.position));
                    }
                }
            }
            Watch();
            if (Time.unscaledTime >= nextFlush)
            {
                nextFlush = Time.unscaledTime + 1f;
                writer?.Flush();
            }
        }

        /// <summary>Mode, module, cursor and mode changes since the last look (called again after Steam Input's update).</summary>
        private static void Watch(string cause = null)
        {
            bool gamepad = KInputManager.currentControllerIsGamepad;
            if (gamepad != lastGamepad)
            {
                lastGamepad = gamepad;
                Write((gamepad ? "controller mode" : "mouse mode") + (cause != null ? " (" + cause + ")" : ""));
            }
            string module = ModuleName();
            if (module != lastModule)
            {
                lastModule = module;
                Write("event system module now " + module);
            }
            if (Cursor.visible != lastVisible)
            {
                lastVisible = Cursor.visible;
                Write("cursor " + (lastVisible ? "shown" : "hidden"));
            }
            object mode = DeckInput.Mode;
            if (mode != lastMode)
            {
                lastMode = mode;
                Write("deck mode now " + (mode == null ? "none" : mode.GetType().Name));
            }
        }

        /// <summary>After Steam Input's update: a switch to controller mode is put down with the actions that were active.</summary>
        public static void AfterSteamInput(SteamInputInterpreter steam)
        {
            if (!started || !On || KInputManager.currentControllerIsGamepad == lastGamepad)
            {
                return;
            }
            StringBuilder cause = new StringBuilder("Steam Input:");
            SteamInputInterpreter.ControllerData[] datas = steam.controllerDatas;
            for (int c = 0; datas != null && c < datas.Length; c++)
            {
                SteamInputInterpreter.ControllerData data = datas[c];
                for (int i = 0; data.digitalDatas != null && i < data.digitalDatas.Length; i++)
                {
                    if (data.digitalDatas[i].down)
                    {
                        cause.Append(' ').Append(Name(steam.m_MainGameActionSetDigitalActionNames, i)).Append(" down");
                    }
                }
                for (int i = 0; data.analogDatas != null && i < data.analogDatas.Length; i++)
                {
                    SteamInputInterpreter.AnalogData analog = data.analogDatas[i];
                    if (Mathf.Abs(analog.x) > Mathf.Epsilon || Mathf.Abs(analog.y) > Mathf.Epsilon)
                    {
                        cause.Append(' ').Append(Name(steam.m_MainGameActionSetAnalogActionNames, i))
                            .Append(" (").Append(analog.x.ToString("0.###")).Append(", ").Append(analog.y.ToString("0.###")).Append(')');
                    }
                }
            }
            Watch(cause.ToString());
        }

        /// <summary>A pad action as the mod's input filter receives it.</summary>
        public static void Action(global::Action action, bool down)
        {
            if (started && On)
            {
                Write("action " + action + (down ? " down" : " up") + ", cursor at " + Pos(new Vector2(KInputManager.virtualCursorPos.x,
                    KInputManager.virtualCursorPos.y)));
            }
        }

        /// <summary>A pointer event one of the mod's HUD controls received.</summary>
        public static void Pointer(string what, Component on, PointerEventData data)
        {
            if (started && On)
            {
                Write(what + " " + (data != null ? data.button.ToString() : "?") + " on " + (on != null ? on.name : "?")
                    + " from " + ModuleName());
            }
        }

        /// <summary>Something the mod did of its own, such as replaying a touch.</summary>
        public static void Note(string text)
        {
            if (started && On)
            {
                Write(text);
            }
        }

        public static void Close()
        {
            if (writer != null)
            {
                try
                {
                    writer.Flush();
                    writer.Dispose();
                }
                catch (Exception)
                {
                }
                writer = null;
            }
            started = false;
        }

        private static void Write(string text)
        {
            try
            {
                if (writer == null)
                {
                    string dir = Path.Combine(KMod.Manager.GetDirectory(), "config", "GravitasToolkit");
                    Directory.CreateDirectory(dir);
                    string path = Path.Combine(dir, "deck-input.log");
                    if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    {
                        string old = Path.Combine(dir, "deck-input.old.log");
                        File.Delete(old);
                        File.Move(path, old);
                    }
                    writer = new StreamWriter(path, true, Encoding.UTF8);
                }
                line.Clear();
                line.Append(System.DateTime.Now.ToString("HH:mm:ss.fff")).Append(" f").Append(Time.frameCount).Append(' ').Append(text);
                writer.WriteLine(line.ToString());
                if (writer.BaseStream.Length > MaxBytes)
                {
                    Close();
                    started = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.InputLog", e);
            }
        }

        private static string ModuleName()
        {
            BaseInputModule module = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentInputModule : null;
            return module != null ? module.GetType().Name : "none";
        }

        private static string Under(Vector2 screen)
        {
            GameObject hit = DeckPanel.HitAt(screen);
            if (hit == null)
            {
                return "nothing";
            }
            Transform t = hit.transform;
            string path = t.name;
            for (int i = 0; i < 2 && t.parent != null; i++)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static string Name(string[] names, int index)
        {
            return names != null && index < names.Length ? names[index] : "#" + index;
        }

        private static string Pos(Vector2 p)
        {
            return "(" + Mathf.RoundToInt(p.x) + ", " + Mathf.RoundToInt(p.y) + ")";
        }
    }
}
