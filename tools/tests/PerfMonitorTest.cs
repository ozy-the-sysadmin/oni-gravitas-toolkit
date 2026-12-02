// PerfMonitor (frame rate meter in the game's colony meters + Performance window) with REAL pointer, wheel and key input
// through Moono's own input feed (OniMoono.Desktop.InputStateFeed, as McDrive and Moono's --input use it): events enter
// the engine like the desktop's, so the event system, KInputController and the camera see them. Launch with -LockInput
// (Moono's --background) so the desktop's cursor cannot replace the injected one.
// arg: steps separated by ';' (screenshots go to <StateDir>\perfshots\<name>.png):
//   on | off (live: the meter appears / disappears, nothing of the feature left) | state | shot:<name> | crop:<name>
//   (the top-left meter area only) | tip:<name> (hover the meter, screenshot with its tooltip) | wait:<s> | speed:<1-3>
//   pause | unpause | scale:<f> | moono:<on|off|auto>
//   meter (real click on the meter: toggles the window) | meterrow (in the game's row, last, same look as calories)
//   meterchange:<s> (the number changes within s seconds, at most twice a second) | tab:<i> | close | scan | moonoclick
//   wheel | pan (middle and right drags over the window) | select (left click on the window over the world) | esc
//   wdrag (title bar drag, then a body drag) | noplace (forget the dragged place) | light:<s> (light every second) | cost:<s> | load:<save name> | menu
//   vsync:<n> | vsyncgame (no switch; the Frame tab follows the game's value) | heights (Frame and Hitches tabs at their own height) | redalert:<on|off> | fullrow:<on|off> (bionic
//   batteries entry shown: the row at its widest)
//   Colony tab (stage 4): scan (real click on MEASURE) | scanwait:<s> (result, rows add up, no wrapper left) | scanmeasuring |
//   scanpaused:<on|off> | wrapcalls | wrappers | colony | expand:<group> | listwheel | listtop:<offset> | fpsavg:<s> |
//   cull:<critters|dupes|items>:<share> (the validation experiments: removes that share, every n-th)
//   Stage 4b: visible[:<min rows>] (cost rows wholly in the list's view, window height)
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features.PerfMonitor;
using UnityEngine;

namespace OniTests
{
    public static class PerfMonitorTest
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static System.Action slowHandler;
        static EventInfo TickerEvent() => typeof(OniKit.Ticker).GetEvent("Update", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        static object feed;
        static MethodInfo fMoved, fDown, fUp, fKeyDown, fKeyUp, fScrolled;
        static Type fMods;
        static float lastX, lastY;
        static string lastWorldFrom;

        // ---- The original Unity player has no input feed: real OS input from inside the game process instead. Every event
        // first checks that the game's own window is in front (else the test stops before sending anything), so a click can
        // never land in another program. Buttons held are released when the test ends (finally in Run).
        static bool osMode;
        static int osHeld; // bit per mouse button held down
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void mouse_event(uint f, int dx, int dy, int data, UIntPtr e);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr e);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);

        static IntPtr OurWindowInFront()
        {
            IntPtr h = GetForegroundWindow();
            GetWindowThreadProcessId(h, out uint pid);
            if (h == IntPtr.Zero || pid != (uint)System.Diagnostics.Process.GetCurrentProcess().Id)
                throw new Exception("the game window is not in front (foreground pid " + pid + "): no OS input sent");
            return h;
        }

        static void OsMouse(string what, float x, float y, int button)
        {
            IntPtr h = OurWindowInFront();
            var p = new POINT { X = Mathf.RoundToInt(x), Y = Mathf.RoundToInt(y) };
            ClientToScreen(h, ref p);
            SetCursorPos(p.X, p.Y);
            uint down = button == 1 ? 0x8u : button == 2 ? 0x20u : 0x2u;
            if (what == "down") { mouse_event(down, 0, 0, 0, UIntPtr.Zero); osHeld |= 1 << button; }
            else if (what == "up") { mouse_event(down << 1, 0, 0, 0, UIntPtr.Zero); osHeld &= ~(1 << button); }
        }

        static void OsReleaseAll()
        {
            for (int b = 0; b < 3; b++)
                if ((osHeld & (1 << b)) != 0) { uint down = b == 1 ? 0x8u : b == 2 ? 0x20u : 0x2u; mouse_event(down << 1, 0, 0, 0, UIntPtr.Zero); }
            osHeld = 0;
        }

        static byte Vk(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.Escape: return 0x1B;
                case KeyCode.Space: return 0x20;
                case KeyCode.F1: return 0x70;
                default: throw new Exception("no virtual key for " + k);
            }
        }

        static bool EnsureFeed()
        {
            if (feed != null || osMode) return true;
            Type t = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = a.GetType("OniMoono.Desktop.InputStateFeed", false);
                if (t != null) break;
            }
            if (t == null) { osMode = true; return true; }
            feed = Activator.CreateInstance(t, true);
            fMoved = t.GetMethod("MouseMoved"); fDown = t.GetMethod("MouseDown"); fUp = t.GetMethod("MouseUp");
            fKeyDown = t.GetMethod("KeyDown"); fKeyUp = t.GetMethod("KeyUp"); fScrolled = t.GetMethod("Scrolled");
            fMods = fDown.GetParameters()[1].ParameterType;
            return true;
        }

        /// <summary>x, y: screen pixels from the top left.</summary>
        static void Mouse(string what, float x, float y, int button = 0)
        {
            float h = Screen.height;
            lastX = x; lastY = y;
            if (osMode) { OsMouse(what, x, y, button); return; }
            fMoved.Invoke(feed, new object[] { new Vector2(x, h - 1f - y) });
            if (what == "down") fDown.Invoke(feed, new object[] { button, Enum.ToObject(fMods, 0), new Vector2(x, y) });
            else if (what == "up") fUp.Invoke(feed, new object[] { button, Enum.ToObject(fMods, 0), new Vector2(x, y) });
        }

        static IEnumerator Click(Vector2 p, int button = 0)
        {
            Mouse("move", p.x, p.y); yield return Kit.Frames(2);
            Mouse("down", p.x, p.y, button); yield return Kit.Frames(2);
            Mouse("up", p.x, p.y, button); yield return null;
        }

        static IEnumerator Drag(Vector2 a, Vector2 b, int button = 0, int steps = 8)
        {
            Mouse("move", a.x, a.y); yield return Kit.Frames(2);
            Mouse("down", a.x, a.y, button); yield return Kit.Frames(2);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                Mouse("move", p.x, p.y); yield return null;
            }
            yield return null;
            Mouse("up", b.x, b.y, button); yield return Kit.Frames(2);
        }

        static IEnumerator Key(KeyCode k)
        {
            if (osMode)
            {
                byte vk = Vk(k); byte sc = (byte)MapVirtualKey(vk, 0);
                OurWindowInFront();
                keybd_event(vk, sc, 0, UIntPtr.Zero); yield return Kit.Frames(2);
                keybd_event(vk, sc, 2, UIntPtr.Zero); yield return Kit.Frames(2);
                yield break;
            }
            fKeyDown.Invoke(feed, new object[] { k, Enum.ToObject(fMods, 0), false, new Vector2(lastX, lastY) });
            yield return Kit.Frames(2);
            fKeyUp.Invoke(feed, new object[] { k, Enum.ToObject(fMods, 0), new Vector2(lastX, lastY) });
            yield return Kit.Frames(2);
        }

        static IEnumerator Wheel(Vector2 p, float notches)
        {
            Mouse("move", p.x, p.y); yield return Kit.Frames(2);
            if (osMode) { OurWindowInFront(); mouse_event(0x0800, 0, 0, Mathf.RoundToInt(notches * 120f), UIntPtr.Zero); yield return Kit.Frames(4); yield break; }
            fScrolled.Invoke(feed, new object[] { new Vector2(0, notches), new Vector2(p.x, p.y) });
            yield return Kit.Frames(4);
        }

        static void Shot(string path)
        {
            Type t = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { t = a.GetType("UnityEngine.ScreenCapture", false); if (t != null) break; }
            t.GetMethod("CaptureScreenshot", new[] { typeof(string) }).Invoke(null, new object[] { path });
        }

        static PerfOverlay O => PerfOverlay.Current;

        /// <summary>Our wrappers still in the scheduler's slot lists.</summary>
        static int CountWrappers()
        {
            var u = Singleton<StateMachineUpdater>.Instance;
            if (u == null) return -1;
            int n = 0;
            foreach (var g in u.bucketGroups) foreach (var l in g.bucketFrames) foreach (var b in l) if (b is PerfTimedBucket) n++;
            return n;
        }

        static void ForeignPostfix() { }

        /// <summary>Centre of a named control of the overlay in screen pixels from the top left.</summary>
        static Vector2 Px(string name)
        {
            var o = O;
            if (o == null) return new Vector2(-1, -1);
            foreach (var t in o.GetComponentsInChildren<RectTransform>(true))
            {
                if (t.name != name || !t.gameObject.activeInHierarchy) continue;
                var c = new Vector3[4];
                t.GetWorldCorners(c);
                return new Vector2((c[0].x + c[2].x) / 2f, Screen.height - (c[0].y + c[2].y) / 2f);
            }
            return new Vector2(-1, -1);
        }

        static PerfMeter M => PerfMeter.Current;
        static Vector2 MeterPx => M != null ? M.CanvasRect(1f).center : new Vector2(-1, -1);
        static bool WinOpen => O != null && O.Window.Open;
        static Vector2 WinPx(float fx, float fy) { var r = O.Window.Rect; return new Vector2((r.x + r.width * fx) * O.Scale, (r.y + r.height * fy) * O.Scale); }

        static string Cam()
        {
            var cc = CameraController.Instance;
            if (cc == null) return "no camera";
            var cam = Camera.main;
            return string.Format(C, "cam={0:F2},{1:F2} ortho={2:F2}", cc.transform.position.x, cc.transform.position.y, cam != null ? cam.orthographicSize : -1f);
        }

        static string Track() => string.Format(C, "fps={0:F0} light={1} keepup={2:F3} s10={3} perMin={4} median={5:F2} vsyncAtScreen={6} hz={7:F2} held={8} paused={9} colony={10} playSinceLoad={11:F0} speed={12} target={13}",
            PerfTrack.Fps, PerfTrack.Light, PerfTrack.KeepUp, PerfTrack.Stutters10s, PerfTrack.StuttersPerMinute(), PerfTrack.MedianMs, PerfTrack.VsyncAtScreen, PerfTrack.RefreshHz,
            PerfTrack.Held, PerfTrack.Paused, PerfTrack.InColony, PerfTrack.PlaySinceLoad, PerfTrack.Speed, PerfTrack.TargetFps);

        static double GameSec() { var c = GameClock.Instance; return c.GetCycle() * 600.0 + c.GetTimeSinceStartOfCycle(); }

        /// <summary>What the colony became: sim mass and heat per cell, items, duplicant cells and errands.</summary>
        static string ColonyHash()
        {
            double mass = 0, heat = 0; long elems = 0;
            for (int c = 0; c < Grid.CellCount; c++) { float m = Grid.Mass[c]; mass += m; heat += m * Grid.Temperature[c]; elems = elems * 31 + Grid.ElementIdx[c]; }
            long dupes = 0; int dn = 0;
            foreach (MinionIdentity mi in Components.LiveMinionIdentities.Items) { dn++; dupes = dupes * 131 + Grid.PosToCell(mi); }
            int items = Components.Pickupables.Count;
            long itemCells = 0; foreach (Pickupable p in Components.Pickupables.Items) if (p != null) itemCells += Grid.PosToCell(p);
            return string.Format(C, "mass={0:R} heat={1:R} elems={2} dupes={3}:{4} items={5}:{6}", mass, heat, elems, dn, dupes, items, itemCells);
        }

        static string State() => "meter=" + (M != null ? "[" + M.Text + "] at " + M.CanvasRect(1f) : "none") + " clicks=" + PerfMeter.Clicks + " taken=" + PerfScreen.Taken
            + (O == null ? " no window yet" : "\n  " + O.State() + "\n  " + O.Window.State()) + "\n  " + Track();

        /// <summary>The calories entry of the game's meter row (the meter's model).</summary>
        static MeterScreen_ValueTrackerDisplayer Calories()
        {
            var ms = MeterScreen.Instance;
            if (ms == null) return null;
            foreach (var d in ms.valueDisplayers) if (d is MeterScreen_Rations) return d;
            return null;
        }

        static string Shape(Transform t)
        {
            var rt = (RectTransform)t;
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            return string.Format(C, "{0} [{1:F1},{2:F1} {3:F1}x{4:F1}]", t.name, c[0].x, Screen.height - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
        }

        /// <summary>Screen pixels, top left origin (the HUD is a screen-space overlay canvas).</summary>
        static Rect CanvasRectOf(RectTransform rt)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            return new Rect(c[0].x, Screen.height - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
        }

        /// <summary>The first line's baseline in screen pixels from the top.</summary>
        static float Baseline(TMPro.TMP_Text t)
        {
            if (t.textInfo == null || t.textInfo.lineCount == 0) return -1f;
            Vector3 w = t.rectTransform.TransformPoint(new Vector3(0f, t.textInfo.lineInfo[0].baseline, 0f));
            return Screen.height - w.y;
        }

        static IEnumerator OpenWindow()
        {
            if (!WinOpen) { yield return Click(MeterPx); yield return Kit.Frames(2); }
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("PerfMonitor", output);
            if (!r.Require(EnsureFeed(), "Moono input feed found")) { r.Summary(); yield break; }
            if (osMode) r.Info("input: real OS input (original player); game focused=" + Application.isFocused);
            string dir = Path.Combine(Kit.StateDir, "perfshots");
            Directory.CreateDirectory(dir);
            try
            {
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                string v = step.Contains(":") ? step.Substring(step.IndexOf(':') + 1) : "";
                string verb = step.Contains(":") ? step.Substring(0, step.IndexOf(':')) : step;
                r.Info("== " + step + " (frame " + Time.frameCount + ")");
                switch (verb)
                {
                    case "on":
                    case "off":
                        GravitasToolkit.Core.Options.Instance.PerfMonitor = verb == "on";
                        GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
                        yield return Kit.Frames(5);
                        bool on = verb == "on";
                        r.Check((M != null) == on, "meter " + (on ? "added" : "removed") + " at once", State());
                        if (!on)
                        {
                            r.Check(O == null, "window and its canvas gone", State());
                            bool left = false;
                            foreach (Transform t in Calories().transform.parent.GetComponentsInChildren<Transform>(true)) if (t.name == "GravitasToolkitFrameRate") left = true;
                            r.Check(!left, "nothing of the feature left in the meter row");
                            r.Check(!PerfFrame.Live && !PerfScan.Busy, "no timers left", PerfFrame.StateLine());
                        }
                        r.Info("moono=" + PerfEnvironment.OnMoono + " sign=" + PerfEnvironment.MoonoSign);
                        break;
                    case "state":
                        r.Info(State() + " " + Cam());
                        break;
                    case "shot":
                    {
                        string path = Path.Combine(dir, v + ".png");
                        Shot(path);
                        yield return Kit.Frames(8);
                        r.Info("shot " + path + " | " + State());
                        break;
                    }
                    case "wait":
                        yield return Kit.RealSeconds(float.Parse(v, C));
                        break;
                    case "speed":
                        SpeedControlScreen.Instance.SetSpeed(int.Parse(v, C) - 1);
                        break;
                    case "pause": Kit.Pause(); yield return Kit.Frames(3); break;
                    case "unpause": Kit.Unpause(); yield return Kit.Frames(3); break;
                    case "vsync": QualitySettings.vSyncCount = int.Parse(v, C); yield return Kit.Frames(3); break;
                    case "scale":
                    {
                        float f = float.Parse(v, C);
                        foreach (var s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(f);
                        yield return Kit.Frames(5);
                        r.Info("scale " + f + ": " + State());
                        break;
                    }
                    case "moono":
                        PerfEnvironment.TestOverride = v == "on" ? true : v == "off" ? (bool?)false : null;
                        PerfOverlay.RemoveCurrent();
                        yield return Kit.Frames(5);
                        r.Info("moono override " + v + ": " + State());
                        break;
                    case "meter":
                    {
                        if (!r.Require(M != null, "meter shown", State())) break;
                        bool before = WinOpen;
                        int clicks = PerfMeter.Clicks;
                        Vector2 p = MeterPx;
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(2);
                        r.Check(WinOpen == before, "press alone does not toggle");
                        Mouse("up", p.x, p.y);
                        int fUp = Time.frameCount;
                        int waited = 0;
                        while (WinOpen == before && waited < 10) { yield return null; waited++; }
                        r.Check(WinOpen != before, "meter click " + (before ? "closes" : "opens") + " the window",
                            "open " + before + " -> " + WinOpen + ", clicks " + clicks + " -> " + PerfMeter.Clicks + ", frames after the release " + (Time.frameCount - fUp));
                        r.Info(State());
                        break;
                    }
                    case "meterrow":
                    {
                        var cal = Calories();
                        if (!r.Require(M != null && cal != null, "meter and calories entry found", State())) break;
                        Transform row = cal.transform.parent;
                        bool spare = M.InSpareRow;
                        // The mod's entries (this meter first, then the clock) share a group at the end of the row.
                        Transform group = M.transform.parent;
                        r.Check(group.parent == row || spare, "meter's group in the game's meter row, or the row below it when the management buttons leave no room",
                            "group " + group.name + " in " + group.parent.name + ", meter row " + row.name);
                        r.Info(spare ? "in the row below the meters (no room in the meter row)" : "in the meter row");
                        if (spare) row = group.parent;
                        int last = -1;
                        for (int i = 0; i < row.childCount; i++) if (row.GetChild(i).gameObject.activeSelf) last = i;
                        r.Check(last == group.GetSiblingIndex() && M.transform.GetSiblingIndex() == 0, "meter first in the row's last shown entry, the mod's group",
                            "group index " + group.GetSiblingIndex() + ", last shown " + last + ", meter in group " + M.transform.GetSiblingIndex());
                        LocText mine = M.GetComponentInChildren<LocText>(), theirs = cal.Label;
                        r.Check(mine.font == theirs.font && Mathf.Abs(mine.fontSize - theirs.fontSize) < 0.01f && mine.color == theirs.color && mine.fontStyle == theirs.fontStyle,
                            "number in the calories font, size, colour and style",
                            string.Format(C, "got {0} {1} {2} {3}, want {4} {5} {6} {7}", mine.font.name, mine.fontSize, mine.color, mine.fontStyle, theirs.font.name, theirs.fontSize, theirs.color, theirs.fontStyle));
                        Rect a = M.CanvasRect(1f), b = cal.GetComponent<RectTransform>() is RectTransform crt ? CanvasRectOf(crt) : default(Rect);
                        r.Check(Mathf.Abs(a.height - b.height) < 0.5f && (spare || Mathf.Abs(a.yMin - b.yMin) < 0.5f), "same height (and top, in the meter row) as the calories entry", "meter " + a + " calories " + b);
                        mine.ForceMeshUpdate(); theirs.ForceMeshUpdate();
                        float mb = Baseline(mine), cb = Baseline(theirs);
                        if (!spare) r.Check(Mathf.Abs(mb - cb) < 0.5f, "number on the calories number's baseline", string.Format(C, "baseline {0:F2} px, calories {1:F2} px", mb, cb));
                        Transform icon = M.transform.Find("Icon"), calIcon = cal.transform.Find("Icon");
                        if (icon != null && icon.gameObject.activeSelf)
                        {
                            Rect ir = CanvasRectOf((RectTransform)icon), cr = CanvasRectOf((RectTransform)calIcon);
                            r.Check(Mathf.Abs(ir.width - cr.width) < 0.5f && (spare || Mathf.Abs(ir.yMin - cr.yMin) < 0.5f), "icon slot as large (and as high) as the calories icon", "icon " + ir + " calories " + cr);
                            var glyph = icon.GetComponentsInChildren<UnityEngine.UI.Image>();
                            r.Info("icon sprite " + (glyph.Length > 1 && glyph[1].sprite != null ? glyph[1].sprite.name : "none"));
                        }
                        r.Check(M.GetComponent<ToolTip>() != null, "meter has the game's tooltip");
                        var sb = new StringBuilder();
                        foreach (Transform t in row) sb.Append("\n    ").Append(Shape(t)).Append(t.gameObject.activeSelf ? "" : " (off)");
                        r.Info("ROW" + sb);
                        // Not covered: nothing of the game's top bar is hit before the meter at its centre.
                        var ped = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = new Vector2(MeterPx.x, Screen.height - MeterPx.y) };
                        var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                        UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, hits);
                        string first = hits.Count > 0 ? hits[0].gameObject.name : "nothing";
                        r.Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(M.transform), "nothing covers the meter", "first hit " + first);
                        break;
                    }
                    case "meterchange":
                    {
                        if (!r.Require(M != null, "meter shown")) break;
                        string first = M.Text;
                        int changes = 0; string last = first;
                        float until = Time.realtimeSinceStartup + float.Parse(v, C), t0 = Time.realtimeSinceStartup;
                        // A frame-rate change: alternate a slow and a normal phase.
                        int n = 0;
                        System.Action slowSome = () => { if ((++n / 30) % 2 == 0) System.Threading.Thread.Sleep(25); };
                        TickerEvent().AddEventHandler(null, slowSome);
                        try
                        {
                            while (Time.realtimeSinceStartup < until)
                            {
                                yield return null;
                                if (M.Text != last) { changes++; last = M.Text; }
                            }
                        }
                        finally { TickerEvent().RemoveEventHandler(null, slowSome); }
                        float secs = Time.realtimeSinceStartup - t0;
                        r.Check(changes > 0, "the number changes", "first [" + first + "] last [" + last + "]");
                        r.Check(changes <= secs * 2f + 1f, "at most twice a second", changes + " changes in " + secs.ToString("F1", C) + " s");
                        break;
                    }
                    case "crop":
                    case "tip":
                    {
                        if (verb == "tip")
                        {
                            Vector2 p = MeterPx;
                            Mouse("move", p.x - 3f, p.y); yield return Kit.Frames(2);
                            Mouse("move", p.x, p.y); yield return Kit.RealSeconds(1.2f);
                        }
                        else
                        {
                            Mouse("move", Screen.width * 0.5f, Screen.height * 0.6f); yield return Kit.Frames(3);
                        }
                        string full = Path.Combine(dir, v + "-full.png");
                        Shot(full);
                        yield return Kit.Frames(8);
                        Rect m = M != null ? M.CanvasRect(1f) : new Rect(0, 0, 1, 1);
                        // The top left of the screen: the whole meter row and what sits below it (the tooltip).
                        int w = Mathf.Min(Screen.width, Mathf.RoundToInt(m.xMax + m.height * 9f)), h = Mathf.Min(Screen.height, Mathf.RoundToInt(m.yMax + m.height * (verb == "tip" ? 6f : 3f)));
                        r.Info("CROP " + full + " 0,0," + w + "x" + h + " meter " + m + (M != null ? " hovering=" + M.GetComponent<ToolTip>().isHovering : ""));
                        break;
                    }
                    case "tab":
                    {
                        int i = int.Parse(v, C);
                        Vector2 p = Px("Tab" + i);
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(1);
                        Mouse("up", p.x, p.y);
                        int fUp = Time.frameCount; int waited = 0;
                        while (O.Window.Tab != i && waited < 10) { yield return null; waited++; }
                        r.Check(O.Window.Tab == i, "tab " + i + " shown", "frames after the release " + (Time.frameCount - fUp));
                        break;
                    }
                    case "close":
                        yield return Click(Px("Close"));
                        yield return null;
                        r.Check(!O.Window.Open, "close button closes");
                        break;
                    case "scan":
                    {
                        // Real click on MEASURE; the pass must start in the click's frame (or the next).
                        Vector2 p = Px("Measure");
                        if (!r.Check(p.x >= 0, "Measure button shown")) break;
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(1);
                        Mouse("up", p.x, p.y);
                        int fUp = Time.frameCount; int waited = 0;
                        while (!PerfScan.Busy && waited < 10) { yield return null; waited++; }
                        r.Check(PerfScan.Busy, "Measure starts the measuring pass", "frames after the release " + (Time.frameCount - fUp) + " " + O.Window.Colony.State());
                        yield return Kit.Frames(2);
                        r.Info("started: " + O.Window.Colony.State());
                        break;
                    }
                    case "scanwait":
                    {
                        // Waits for the pass to end (v: timeout s), then prints the result, the page and the cost of the pass.
                        float until = Time.realtimeSinceStartup + (v.Length > 0 ? float.Parse(v, C) : 90f);
                        long c0 = PerfMonitorFeature.CostTicks, f0 = PerfMonitorFeature.CostFrames;
                        while (PerfScan.Busy && Time.realtimeSinceStartup < until) yield return Kit.RealSeconds(0.5f);
                        r.Check(!PerfScan.Busy && PerfScan.Result != null, "measuring pass finished", PerfScan.Problem ?? (PerfScan.Busy ? "still busy " + PerfScan.State + " counted " + PerfScan.Counted : "no result"));
                        var res = PerfScan.Result;
                        if (res != null)
                        {
                            r.Info("RESULT " + PerfScan.Describe(res));
                            r.Check(Math.Abs(res.SumMs - res.FrameMs) <= 0.02 * res.FrameMs + 0.01, "rows add up to the measured frame", res.SumMs.ToString("F3", C) + " vs " + res.FrameMs.ToString("F3", C));
                            r.Info(string.Format(C, "worst pass tick {3:F2} ms; pass own time per counted frame {0:F3} ms; feature callback during the wait {1:F2} us/frame; wrappers left={2}", PerfScan.LastPassOwnMs,
                                (PerfMonitorFeature.CostFrames - f0) > 0 ? (PerfMonitorFeature.CostTicks - c0) * 1e6 / System.Diagnostics.Stopwatch.Frequency / (PerfMonitorFeature.CostFrames - f0) : -1, PerfBuckets.Wrapped.Count + "/" + PerfBuckets.LeftWrapped, PerfScan.WorstTickMs));
                        }
                        r.Check(CountWrappers() == 0, "no wrapper left in the scheduler", CountWrappers().ToString(C));
                        if (O != null) r.Info("PAGE " + O.Window.Colony.State());
                        break;
                    }
                    case "scanmeasuring":
                    {
                        float until = Time.realtimeSinceStartup + 30f;
                        while (PerfScan.State != PerfScan.Phase.Measuring && Time.realtimeSinceStartup < until) yield return null;
                        r.Check(PerfScan.State == PerfScan.Phase.Measuring, "the pass is measuring", PerfScan.State + " " + PerfFrame.StateLine());
                        yield return Kit.Frames(3);
                        long calls = 0; foreach (var w in PerfBuckets.Wrapped) calls += w.Calls;
                        r.Info("wrapped=" + PerfBuckets.Wrapped.Count + " in scheduler=" + CountWrappers() + " wrapper calls so far=" + calls + " counting=" + PerfFrame.Counting);
                        break;
                    }
                    case "wrapcalls":
                    {
                        long calls = 0; foreach (var w in PerfBuckets.Wrapped) calls += w.Calls;
                        r.Info("WRAPCALLS " + calls + " wrapped=" + PerfBuckets.Wrapped.Count + " counting=" + PerfFrame.Counting + " live=" + PerfFrame.Live);
                        break;
                    }
                    case "wrappers":
                        r.Info("wrappers in the scheduler now: " + CountWrappers() + " scan=" + PerfScan.State + " timers " + PerfFrame.StateLine());
                        break;
                    case "cull":
                    {
                        // cull:<critters|items>:<share>: removes that share of them (every n-th, in list order), as a player
                        // could (the validation experiments). Prints how many before and after.
                        string[] a = v.Split(':');
                        float share = float.Parse(a[1], C);
                        var list = new System.Collections.Generic.List<GameObject>();
                        if (a[0] == "critters")
                        {
                            foreach (Brain b in Components.Brains.Items)
                            {
                                if (b == null) continue;
                                var id = b.GetComponent<KPrefabID>();
                                if (id != null && id.HasTag(GameTags.Creature) && !id.HasTag(GameTags.BaseMinion)) list.Add(b.gameObject);
                            }
                        }
                        else if (a[0] == "dupes")
                        {
                            foreach (MinionIdentity mi in Components.LiveMinionIdentities.Items) if (mi != null) list.Add(mi.gameObject);
                        }
                        else
                        {
                            foreach (Pickupable pk in Components.Pickupables.Items)
                            {
                                if (pk != null && pk.storage == null && pk.KPrefabID != null && !pk.KPrefabID.HasTag(GameTags.Creature) && !pk.KPrefabID.HasTag(GameTags.BaseMinion)) list.Add(pk.gameObject);
                            }
                        }
                        int removed = 0; double acc = 0;
                        foreach (var go in list)
                        {
                            acc += share;
                            if (acc >= 1.0) { acc -= 1.0; Util.KDestroyGameObject(go); removed++; }
                        }
                        yield return Kit.Frames(5);
                        r.Info("CULL " + a[0] + ": " + list.Count + " found, " + removed + " removed; counts now " + PerfColonyCounts.Take().Critters + " critters, " + PerfColonyCounts.Take().LooseItems + " loose items, " + Components.LiveMinionIdentities.Count + " Duplicants");
                        break;
                    }
                    case "colony":
                        r.Info("COLONY " + (O != null ? O.Window.Colony.State() : "no overlay"));
                        break;
                    case "fpsavg":
                    {
                        // fpsavg:<s>: frames / real time over s seconds of play, and game seconds advanced per real second.
                        float secs = float.Parse(v, C);
                        int f0 = Time.frameCount; double g0 = GameSec(); float t0 = Time.realtimeSinceStartup;
                        yield return Kit.RealSeconds(secs);
                        float dt = Time.realtimeSinceStartup - t0;
                        r.Info(string.Format(C, "FPSAVG {0:F2} fps over {1:F1} s, game speed reached {2:F3}x, scan={3}", (Time.frameCount - f0) / dt, dt, (GameSec() - g0) / dt, PerfScan.State));
                        break;
                    }
                    case "scanpaused":
                        // Tests only: let the pass count while paused (for the exactness run inside one paused frame).
                        PerfScan.TestCountWhilePaused = v == "on";
                        break;
                    case "expand":
                    {
                        Vector2 p = Px("Group" + v);
                        if (!r.Check(p.x >= 0, "group row " + v + " shown")) break;
                        // Scroll it into view first.
                        var row = O.Window.Colony.GroupRow(int.Parse(v, C));
                        O.Window.Colony.Scroll.Reveal(-row.anchoredPosition.y, -row.anchoredPosition.y + 22f);
                        yield return Kit.Frames(2);
                        p = Px("Group" + v);
                        yield return Click(p); yield return Kit.Frames(3);
                        r.Check(O.Window.Colony.Expanded == int.Parse(v, C), "a click on the row opens its parts", O.Window.Colony.State());
                        break;
                    }
                    case "listwheel":
                    {
                        // The wheel over the list scrolls it and leaves the camera.
                        string before = Cam();
                        float off0 = O.Window.Colony.Scroll.Offset;
                        yield return Wheel(WinPx(0.5f, 0.6f), -3f);
                        float off1 = O.Window.Colony.Scroll.Offset;
                        yield return Kit.RealSeconds(1f);
                        r.Check(off1 > off0 || O.Window.Colony.State().Contains("content=") && O.Window.Colony.Scroll.ViewHeight >= O.Window.Colony.ScrollContent - 1f, "wheel scrolls the list", off0 + " -> " + off1);
                        r.Check(before == Cam(), "wheel over the list leaves the camera", before + " -> " + Cam());
                        yield return Wheel(WinPx(0.5f, 0.6f), 3f);
                        break;
                    }
                    case "listtop":
                        O.Window.Colony.Scroll.SetOffset(float.Parse(v.Length > 0 ? v : "0", C));
                        yield return Kit.Frames(2);
                        break;
                    case "visible":
                    {
                        // visible[:<min rows>]: group rows wholly inside the list's view at its current scroll, and the window's height.
                        var col = O.Window.Colony;
                        float off = col.Scroll.Offset, view = col.Scroll.ViewHeight;
                        int rows = 0, shown = 0;
                        for (int g = 0; g < PerfGroups.Count; g++)
                        {
                            var row = col.GroupRow(g);
                            if (!row.gameObject.activeSelf) continue;
                            shown++;
                            float y = -row.anchoredPosition.y;
                            if (y >= off - 0.5f && y + row.sizeDelta.y <= off + view + 0.5f) rows++;
                        }
                        r.Info(string.Format(C, "VISIBLE rows {0} of {1} in view {2:F0} (offset {3:F0}, content {4:F0}); window height {5:F0} fit {6:F3} {7} screen {8}x{9}",
                            rows, shown, view, off, col.ScrollContent, O.Window.Height, O.Window.Fit, O.Window.Band, Screen.width, Screen.height));
                        if (v.Length > 0) r.Check(rows >= int.Parse(v, C), "at least " + v + " cost rows visible without scrolling", rows.ToString(C));
                        break;
                    }
                    case "moonoclick":
                    {
                        string opened = null;
                        var keep = PerfWindow.OpenUrl;
                        PerfWindow.OpenUrl = u => opened = u;
                        try
                        {
                            Vector2 p = Px("Open");
                            if (r.Check(p.x >= 0, "Moono card button shown"))
                            {
                                Mouse("move", p.x, p.y);
                            }
                        }
                        finally { }
                        yield return Kit.Frames(3);
                        Vector2 q = Px("Open");
                        if (q.x >= 0)
                        {
                            Mouse("down", q.x, q.y); yield return Kit.Frames(2);
                            Mouse("up", q.x, q.y); yield return Kit.Frames(2);
                        }
                        PerfWindow.OpenUrl = keep;
                        r.Check(opened == PerfText.MoonoUrl, "Moono button opens the Workshop page", opened ?? "nothing opened");
                        break;
                    }
                    case "wheel":
                    {
                        string before = Cam();
                        int taken = PerfScreen.Taken;
                        yield return Wheel(WinPx(0.5f, 0.6f), 3f);
                        yield return Wheel(WinPx(0.5f, 0.6f), -3f);
                        string after = Cam();
                        r.Check(before == after, "wheel over the window leaves the camera", before + " -> " + after + " taken " + (PerfScreen.Taken - taken));
                        break;
                    }
                    case "pan":
                    {
                        string before = Cam();
                        yield return Drag(WinPx(0.3f, 0.5f), WinPx(0.6f, 0.7f), 2);
                        string mid = Cam();
                        yield return Drag(WinPx(0.3f, 0.5f), WinPx(0.6f, 0.7f), 1);
                        string after = Cam();
                        r.Check(before == mid && mid == after, "middle and right drags over the window leave the camera", before + " / " + mid + " / " + after);
                        break;
                    }
                    case "select":
                    {
                        Kit.Deselect();
                        yield return Click(WinPx(0.4f, 0.5f));
                        yield return Kit.Frames(3);
                        r.Check(SelectTool.Instance.selected == null, "left click on the window selects nothing in the world", SelectTool.Instance.selected != null ? SelectTool.Instance.selected.name : "none");
                        break;
                    }
                    case "esc":
                    {
                        yield return OpenWindow();
                        if (!r.Require(WinOpen, "window open before Escape")) break;
                        yield return Key(KeyCode.Escape);
                        r.Check(!O.Window.Open, "Escape closes the window");
                        bool pauseMenu = PauseScreen.Instance != null && PauseScreen.Instance.IsScreenActive();
                        r.Check(!pauseMenu, "that Escape did not open the pause menu");
                        if (Game.Instance != null)
                        {
                            yield return OpenWindow();
                            yield return Key(KeyCode.Escape);
                            yield return Key(KeyCode.Escape);
                            yield return Kit.Frames(5);
                            pauseMenu = PauseScreen.Instance != null && PauseScreen.Instance.IsScreenActive();
                            r.Check(pauseMenu, "second Escape opens the pause menu");
                            int clicks = PerfMeter.Clicks;
                            yield return Click(MeterPx); yield return Kit.Frames(2);
                            r.Check(!WinOpen, "a click where the meter is does not open the window over the pause menu", "clicks " + clicks + " -> " + PerfMeter.Clicks);
                            yield return Key(KeyCode.Escape);
                            yield return Kit.Frames(5);
                            r.Check(!(PauseScreen.Instance != null && PauseScreen.Instance.IsScreenActive()), "pause menu closed again");
                        }
                        break;
                    }
                    case "wdrag":
                    {
                        yield return OpenWindow();
                        Vector2 p0 = O.Window.Pos;
                        Vector2 t = WinPx(0.3f, 0.03f);
                        yield return Drag(t, t + new Vector2(-300, 200));
                        Vector2 p1 = O.Window.Pos;
                        r.Check((p1 - p0).magnitude > 50f, "title bar drag moves the window", p0 + " -> " + p1);
                        yield return Drag(WinPx(0.5f, 0.5f), WinPx(0.5f, 0.5f) + new Vector2(200, 100));
                        r.Check((O.Window.Pos - p1).magnitude < 1f, "body drag does not move it", O.Window.Pos.ToString());
                        yield return Click(Px("Close")); yield return null;
                        yield return Click(MeterPx); yield return null;
                        r.Check((O.Window.Pos - p1).magnitude < 2f, "reopens at the dragged place", O.Window.Pos.ToString());
                        GravitasToolkit.Core.Options.Instance.PerfMonitorWindowPlace = null;
                        PerfMonitorFeature.SaveOptions();
                        yield return Click(Px("Close")); yield return null;
                        break;
                    }
                    case "noplace":
                    {
                        GravitasToolkit.Core.Options.Instance.PerfMonitorWindowPlace = null;
                        PerfMonitorFeature.SaveOptions();
                        if (WinOpen) { yield return Click(Px("Close")); yield return null; }
                        break;
                    }
                    case "fit":
                    {
                        // Every visible text of the overlay inside its box (no wrap past the box, no ellipsis).
                        int bad = 0, n = 0;
                        foreach (var t in O.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
                        {
                            if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                            n++;
                            t.ForceMeshUpdate();
                            var rect = t.rectTransform.rect;
                            bool over = t.isTextTruncated || t.preferredHeight > rect.height + 1f || (t.textWrappingMode == TMPro.TextWrappingModes.NoWrap && t.preferredWidth > rect.width + 1f);
                            if (over) { bad++; r.Info(string.Format(C, "  overflow: [{0}] pref {1:F0}x{2:F0} box {3:F0}x{4:F0}", t.text, t.preferredWidth, t.preferredHeight, rect.width, rect.height)); }
                        }
                        r.Check(bad == 0, "all " + n + " visible texts fit their boxes", bad + " overflow");
                        break;
                    }
                    case "slow":
                    case "spike":
                    {
                        // slow:<ms> sleeps every frame (the game cannot keep up); spike:<ms> every 20th frame (stutters); 0 stops.
                        // spike:<ms>:<n> sleeps every n-th frame (spike:25:3 under vsync: most frames on time, the rate well below the screen's).
                        string[] sa = v.Split(':');
                        int sleep = int.Parse(sa[0], C);
                        int nth = sa.Length > 1 ? int.Parse(sa[1], C) : 20;
                        if (slowHandler != null) { TickerEvent().RemoveEventHandler(null, slowHandler); slowHandler = null; }
                        if (sleep > 0)
                        {
                            bool every = verb == "slow";
                            int n = 0;
                            slowHandler = () => { if (every || ++n % nth == 0) System.Threading.Thread.Sleep(sleep); };
                            TickerEvent().AddEventHandler(null, slowHandler);
                        }
                        break;
                    }
                    case "light":
                    {
                        int n = int.Parse(v, C);
                        for (int i = 0; i < n; i++)
                        {
                            yield return Kit.RealSeconds(1f);
                            r.Info("t=" + i + " " + Track());
                        }
                        break;
                    }
                    case "cost":
                    {
                        float s = float.Parse(v, C);
                        PerfMonitorFeature.CostTicks = 0; PerfMonitorFeature.CostFrames = 0;
                        int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
                        yield return Kit.RealSeconds(s);
                        double us = PerfMonitorFeature.CostTicks * 1e6 / System.Diagnostics.Stopwatch.Frequency / Math.Max(1, PerfMonitorFeature.CostFrames);
                        int frames = Time.frameCount - f0;
                        double[] rr = new double[PerfFrame.RowCount], ss = new double[PerfFrame.SubCount];
                        PerfFrame.Read(rr, ss, out double fms, out double fsec, out double fcalls, out float flong);
                        double timersUs = PerfFrame.Live ? fcalls * PerfFrame.PairTicks / PerfFrame.TicksPerMs * 1000.0 : 0;
                        r.Info(string.Format(C, "COST window_open={0} tab={7} frames={1} fps={2:F1} feature_us_per_frame={3:F2} timers_live={4} timed_calls_per_frame={5:F1} timers_us_per_frame={6:F2} | {8}",
                            O != null && O.Window.Open, frames, frames / (Time.realtimeSinceStartup - t0), us, PerfFrame.Live, PerfFrame.Live ? fcalls : 0, timersUs, O != null ? O.Window.Tab : -1, PerfFrame.StateLine()));
                        break;
                    }
                    case "load":
                        LoadScreen.DoLoad(Path.Combine(Kit.SaveDir, v + ".sav"));
                        yield return Kit.RealSeconds(3f);
                        break;
                    case "redalert":
                        ClusterManager.Instance.activeWorld.AlertManager.ToggleRedAlert(v == "on");
                        yield return Kit.Frames(10);
                        break;
                    case "fullrow":
                    {
                        // The bionic batteries entry, normally shown only with bionic Duplicants: the row at its widest.
                        var ms = MeterScreen.Instance;
                        foreach (var d in ms.valueDisplayers) if (d is MeterScreen_Electrobanks) d.gameObject.SetActive(v == "on");
                        if (M != null) M.transform.SetAsLastSibling();
                        yield return Kit.Frames(5);
                        r.Info("fullrow " + v + ": meter " + (M != null ? M.CanvasRect(1f).ToString() : "none"));
                        break;
                    }
                    case "agree":
                    {
                        yield return OpenWindow();
                        if (O.Window.Tab != 0) { yield return Click(Px("Tab0")); yield return Kit.Frames(2); }
                        // Every frame for v seconds: the meter's number and the window's Frame rate (Colony tab) must match.
                        float s = float.Parse(v, C);
                        int frames = 0, compared = 0, bad = 0;
                        string firstBad = null;
                        float until = Time.realtimeSinceStartup + s;
                        while (Time.realtimeSinceStartup < until)
                        {
                            yield return null;
                            frames++;
                            if (O == null || !O.Window.Open || O.Window.Hidden || O.Window.Tab != 0) continue;
                            compared++;
                            string want = M != null ? M.Text.Split(' ')[0] : "no meter";
                            if (O.Window.FrameRateText.Split(' ')[0] != want) { bad++; if (firstBad == null) firstBad = "meter " + want + " window " + O.Window.FrameRateText + " frame " + Time.frameCount; }
                        }
                        r.Check(compared > 0 && bad == 0, "meter and window show the same fps every frame", string.Format(C, "frames={0} compared={1} mismatches={2} {3} | {4}", frames, compared, bad, firstBad, Track()));
                        break;
                    }
                    case "hitches":
                        r.Info("HITCHES " + (O != null ? O.Window.HitchesState() : "no overlay") + "\n  " + PerfHitches.Summary());
                        break;
                    case "range":
                    {
                        int i = int.Parse(v, C);
                        Vector2 p = Px("Range" + i);
                        if (!r.Check(p.x >= 0, "range button " + i + " shown")) break;
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(1);
                        Mouse("up", p.x, p.y);
                        int fUp = Time.frameCount; int waited = 0;
                        while (O.Window.Hitches.Range != i && waited < 10) { yield return null; waited++; }
                        r.Check(O.Window.Hitches.Range == i, "range " + i + " selected", "frames after the release " + (Time.frameCount - fUp));
                        break;
                    }
                    case "autosave":
                    {
                        // The game's own cycle autosave (GameClock.DoAutoSave): written into the run home's autosave folder.
                        int saves = PerfHitches.CauseTimes[(int)HitchCause.Saving];
                        string asDir = SaveLoader.GetActiveAutoSavePath();
                        r.Info("autosave into " + asDir);
                        // OniProbe switches the game's autosave off for test colonies; on for this one call only.
                        bool off = Klei.GenericGameSettings.instance.disableAutosave;
                        Klei.GenericGameSettings.instance.disableAutosave = false;
                        try { typeof(GameClock).GetMethod("DoAutoSave", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(GameClock.Instance, new object[] { GameClock.Instance.GetCycle() }); }
                        finally { Klei.GenericGameSettings.instance.disableAutosave = off; }
                        bool wasOpen = O != null && O.Window.Open;
                        // The save runs a few frames later and takes seconds on a large colony (8 s on McBench on the
                        // original player): wait for it, then a few frames for the hitch to be read.
                        float until = Time.realtimeSinceStartup + 20f;
                        while (PerfHitches.CauseTimes[(int)HitchCause.Saving] == saves && Time.realtimeSinceStartup < until) yield return null;
                        yield return Kit.Frames(5);
                        r.Check(PerfHitches.CauseTimes[(int)HitchCause.Saving] > saves, "the autosave's freeze is put down to Saving", "saving hitches " + saves + " -> " + PerfHitches.CauseTimes[(int)HitchCause.Saving] + " | " + PerfHitches.Summary());
                        r.Check(O != null && O.Window.Open == wasOpen, "the window is as it was after the autosave", "open before " + wasOpen + " after " + (O != null && O.Window.Open));
                        break;
                    }
                    case "gcspike":
                    {
                        // A collection with many live objects: a long memory clean-up in one frame.
                        int mem = PerfHitches.CauseTimes[(int)HitchCause.Memory];
                        var keep = new System.Collections.Generic.List<object[]>(4000000);
                        for (int i = 0; i < 4000000; i++) keep.Add(new object[1]);
                        yield return null;
                        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                        GC.Collect();
                        double gms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        yield return Kit.Frames(3);
                        GC.KeepAlive(keep);
                        keep = null;
                        r.Info(string.Format(C, "GC.Collect took {0:F1} ms; memory hitches {1} -> {2} | {3}", gms, mem, PerfHitches.CauseTimes[(int)HitchCause.Memory], PerfHitches.Summary()));
                        break;
                    }
                    case "world":
                    {
                        int from = ClusterManager.Instance.activeWorldId, to = -1;
                        foreach (WorldContainer w in ClusterManager.Instance.WorldContainers)
                            if (w != null && w.id != from && !w.IsModuleInterior) { to = w.id; if (v != "any" && w.IsDiscovered) break; }
                        if (v == "back" && lastWorldFrom != null) to = int.Parse(lastWorldFrom, C);
                        if (!r.Check(to >= 0, "another asteroid exists")) break;
                        lastWorldFrom = from.ToString(C);
                        int sw = PerfHitches.CauseTimes[(int)HitchCause.Switching];
                        ClusterManager.Instance.SetActiveWorld(to);
                        yield return Kit.Frames(10);
                        r.Info("world " + from + " -> " + ClusterManager.Instance.activeWorldId + "; switching hitches " + sw + " -> " + PerfHitches.CauseTimes[(int)HitchCause.Switching]);
                        break;
                    }
                    case "freeze":
                    {
                        // One frame of v ms with nothing the game shows: an Unknown freeze.
                        int ms = int.Parse(v, C);
                        System.Action once = null;
                        once = () => { System.Threading.Thread.Sleep(ms); TickerEvent().RemoveEventHandler(null, once); };
                        TickerEvent().AddEventHandler(null, once);
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "place":
                    {
                        Rect w = O.Window.Rect, b = O.AnchorRect;
                        string band = O.Window.Band;
                        string[] parts = band.Substring(5).Split(new[] { ".." }, StringSplitOptions.None);
                        float top = float.Parse(parts[0], C), bottom = float.Parse(parts[1], C);
                        Rect clear = new Rect(b.x - 12f, b.y - 12f, b.width + 24f, b.height + 24f);
                        bool fits = bottom - top >= w.height;
                        r.Info(string.Format(C, "PLACE window={0} meter={1} {2} canvas={3} scale={4:F3} screen={5}x{6} bandFits={7}", w, b, band, O.CanvasSize, O.Scale, Screen.width, Screen.height, fits));
                        r.Check(!w.Overlaps(clear), "window at least 12 units clear of the meter");
                        r.Check(w.yMin >= b.yMax, "window below the meter", "window top " + w.yMin + ", meter bottom " + b.yMax);
                        if (fits) r.Check(w.yMin >= top - 0.5f && w.yMax <= bottom + 0.5f, "window between the top bar and the bottom toolbar");
                        else r.Info("band smaller than the window: overlap top " + Mathf.Max(0, top - w.yMin) + ", bottom " + Mathf.Max(0, w.yMax - bottom));
                        break;
                    }
                    case "heights":
                    {
                        yield return OpenWindow();
                        var hs = new float[3];
                        for (int i = 0; i < 3; i++)
                        {
                            yield return Click(Px("Tab" + i)); yield return Kit.Frames(3);
                            hs[i] = O.Window.Height;
                        }
                        r.Info(string.Format(C, "HEIGHTS colony={0:F0} frame={1:F0} hitches={2:F0} fit={3:F3}", hs[0], hs[1], hs[2], O.Window.Fit));
                        r.Check(hs[1] == PerfWindow.WinH && hs[2] == PerfWindow.WinH, "Frame and Hitches tabs at their own height", hs[1] + ", " + hs[2] + " want " + PerfWindow.WinH);
                        r.Check(hs[0] >= PerfWindow.WinH, "Colony tab at least as tall (tall once measured)", hs[0].ToString(C));
                        yield return Click(Px("Tab0")); yield return Kit.Frames(3);
                        break;
                    }
                    case "hz":
                        r.Info("HZ " + PerfTrack.RefreshSources() + " shown=" + O.Window.State());
                        break;
                    case "wheelctl":
                    {
                        // Control for W22: the same wheel over the world with the window closed zooms the camera.
                        Vector2 at = WinPx(0.5f, 0.6f);
                        bool wasOpen = O.Window.Open;
                        if (wasOpen) { yield return Click(Px("Close")); yield return null; }
                        string before = Cam();
                        yield return Wheel(at, 3f);
                        string mid = Cam();
                        yield return Wheel(at, -3f);
                        r.Check(before != mid, "control: wheel over the world (window closed) zooms", before + " -> " + mid + " -> " + Cam());
                        if (wasOpen) { yield return Click(MeterPx); yield return null; }
                        break;
                    }
                    case "panctl":
                    {
                        Vector2 a = WinPx(0.3f, 0.5f), b2 = WinPx(0.6f, 0.7f);
                        bool wasOpen = O.Window.Open;
                        if (wasOpen) { yield return Click(Px("Close")); yield return null; }
                        string before = Cam();
                        yield return Drag(a, b2, 2);
                        string mid = Cam();
                        yield return Drag(b2, a, 2);
                        r.Check(before != mid, "control: middle drag over the world (window closed) pans", before + " -> " + mid + " -> " + Cam());
                        if (wasOpen) { yield return Click(MeterPx); yield return null; }
                        break;
                    }
                    case "dig":
                    {
                        // W20: dig tool active, click on the window: no dig order under it; control with the window closed.
                        Vector2 at = WinPx(0.45f, 0.55f);
                        Vector3 world = Camera.main.ScreenToWorldPoint(new Vector3(at.x, Screen.height - at.y, -Camera.main.transform.position.z));
                        int cell = Grid.PosToCell(world);
                        PlayerController.Instance.ActivateTool(DigTool.Instance);
                        yield return Kit.Frames(3);
                        yield return Click(at);
                        yield return Kit.Frames(3);
                        bool orderOpen = Grid.IsValidCell(cell) && Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null;
                        r.Check(!orderOpen, "dig tool click on the window places no dig order", "cell " + cell + " solid=" + (Grid.IsValidCell(cell) && Grid.Solid[cell]));
                        if (O.Window.Open) { yield return Click(Px("Close")); yield return null; }
                        PlayerController.Instance.ActivateTool(DigTool.Instance);
                        yield return Kit.Frames(3);
                        yield return Click(at);
                        yield return Kit.Frames(3);
                        bool orderClosed = Grid.IsValidCell(cell) && Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null;
                        r.Info("control (window closed): dig order at the same cell = " + orderClosed + " (only possible on a solid cell: " + (Grid.IsValidCell(cell) && Grid.Solid[cell]) + ")");
                        if (orderClosed) { var go = Grid.Objects[cell, (int)ObjectLayer.DigPlacer]; if (go != null) go.Trigger((int)GameHashes.Cancel); }
                        PlayerController.Instance.ActivateTool(SelectTool.Instance);
                        yield return Kit.Frames(3);
                        yield return Click(MeterPx); yield return null;
                        break;
                    }
                    case "keys":
                    {
                        // W23: game shortcuts with the window open.
                        if (!O.Window.Open) { yield return Click(MeterPx); yield return null; }
                        Mouse("move", WinPx(0.5f, 0.5f).x, WinPx(0.5f, 0.5f).y); yield return null;
                        bool p0 = Kit.Paused;
                        yield return Key(KeyCode.Space); yield return Kit.Frames(3);
                        bool p1 = Kit.Paused;
                        yield return Key(KeyCode.Space); yield return Kit.Frames(3);
                        bool p2 = Kit.Paused;
                        r.Check(p1 != p0 && p2 == p0, "Space pauses and unpauses with the window open", p0 + " " + p1 + " " + p2);
                        HashedString m0 = OverlayScreen.Instance.mode;
                        yield return Key(KeyCode.F1); yield return Kit.Frames(5);
                        HashedString m1 = OverlayScreen.Instance.mode;
                        yield return Key(KeyCode.F1); yield return Kit.Frames(5);
                        r.Check(m1 != m0, "F1 opens the oxygen overlay with the window open", m0 + " -> " + m1 + " -> " + OverlayScreen.Instance.mode);
                        r.Check(O.Window.Open, "window still open after the shortcuts");
                        break;
                    }
                    case "loadclick":
                    {
                        // B10: clicks where the meter is while a colony loads.
                        Vector2 p = MeterPx;
                        LoadScreen.DoLoad(Path.Combine(Kit.SaveDir, v + ".sav"));
                        for (int i = 0; i < 6; i++)
                        {
                            Mouse("move", p.x, p.y); yield return null;
                            Mouse("down", p.x, p.y); yield return null;
                            Mouse("up", p.x, p.y); yield return null;
                        }
                        r.Info("clicks sent during the load; overlay=" + (O != null) + " loading=" + App.isLoading);
                        yield return Kit.RealSeconds(3f);
                        break;
                    }
                    case "errorscreen":
                    {
                        // B15: the game's error screen, then a click on the meter.
                        Debug.LogException(new Exception("GravitasToolkit PerfMonitor test: the game's error screen (not a real error)"));
                        yield return Kit.RealSeconds(2f);
                        bool dialog = false;
                        foreach (var d in UnityEngine.Object.FindObjectsOfType<ReportErrorDialog>()) if (d.gameObject.activeInHierarchy) dialog = true;
                        r.Info("error dialog up=" + dialog + " " + State());
                        Shot(Path.Combine(dir, "B15-error-screen.png")); yield return Kit.Frames(8);
                        int clicks = PerfMeter.Clicks;
                        if (M != null) { yield return Click(MeterPx); yield return Kit.Frames(3); }
                        bool still = false;
                        foreach (var d in UnityEngine.Object.FindObjectsOfType<ReportErrorDialog>()) if (d.gameObject.activeInHierarchy) still = true;
                        r.Check(!dialog || still, "the error screen stays up after a click on the meter", "before=" + dialog + " after=" + still);
                        r.Info("after click: clicks " + clicks + " -> " + PerfMeter.Clicks + " " + State());
                        Shot(Path.Combine(dir, "B15-after-click.png")); yield return Kit.Frames(8);
                        break;
                    }
                    case "frame":
                        r.Info("FRAME " + (O != null ? O.Window.FrameState() : "no overlay") + "\n  " + PerfFrame.StateLine() + "\n  calls/frame by slot: " + PerfFrame.SlotCalls()
                            + "\n  timed: " + PerfFrame.Describe() + "\n  owners: " + PerfFrame.Owners() + "\n  waitingNamed=" + PerfHitches.WaitingNamed);
                        break;
                    case "guards":
                    {
                        string g = PerfFrame.GuardReport();
                        r.Info("GUARDS " + g);
                        r.Check(!g.Contains("=GUARDED"), "no timing target is on Moono's guard list", g);
                        break;
                    }
                    case "guardsall":
                    {
                        // Moono fills its guard list only for the tweaks it was told are on (ModOverlaps.Install, from its
                        // Tweaks menu). Here every tweak's name goes in for the check, so the list is the widest it can be;
                        // the real set is put back afterwards.
                        Assembly gt = null;
                        foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "OniMoono.GameTweaks") gt = a;
                        if (!r.Check(gt != null, "OniMoono.GameTweaks loaded")) break;
                        Type mo = gt.GetType("OniMoono.GameTweaks.ModOverlaps");
                        FieldInfo ef = mo.GetField("enabled", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                        var keepSet = ef.GetValue(null);
                        var all = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                        foreach (Type t in gt.GetTypes())
                        {
                            FieldInfo nf = t.GetField("Name", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                            if (nf != null && nf.FieldType == typeof(string)) { string nm = nf.GetValue(null) as string; if (!string.IsNullOrEmpty(nm)) all.Add(nm); }
                        }
                        r.Info("enabled before: " + ((System.Collections.Generic.HashSet<string>)keepSet).Count + "; tweak names found: " + all.Count + " (" + string.Join(",", new System.Collections.Generic.List<string>(all).ToArray()) + ")");
                        ef.SetValue(null, all);
                        string g;
                        try { g = PerfFrame.GuardReport(); }
                        finally { ef.SetValue(null, keepSet); }
                        r.Info("GUARDS(all tweaks) " + g);
                        r.Check(!g.Contains("timed!"), "no target on Moono's guard list (every tweak counted) is timed", g);
                        break;
                    }
                    case "vsyncsrc":
                        r.Info("VSYNC " + PerfEnvironment.VsyncSources() + " " + PerfTrack.RefreshSources());
                        break;
                    case "button":
                    {
                        // A real click on a named control of the overlay (Copy, Record).
                        Vector2 p = Px(v);
                        if (!r.Check(p.x >= 0, "control " + v + " shown")) break;
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(1);
                        Mouse("up", p.x, p.y); yield return Kit.Frames(2);
                        r.Info("clicked " + v + ": " + O.Window.FrameState());
                        break;
                    }
                    case "vsyncgame":
                    {
                        // The Frame tab only shows the game's vertical sync: no switch, and it follows the game's value.
                        r.Check(Px("Vsync").x < 0, "no vertical sync switch on the Frame tab", PerfEnvironment.VsyncSources());
                        int keep = QualitySettings.vSyncCount;
                        try
                        {
                            foreach (int want in new[] { 0, 1 })
                            {
                                QualitySettings.vSyncCount = want;
                                yield return Kit.RealSeconds(1.2f);
                                string shown = O.Window.FrameState();
                                string label = want > 0 ? "vsync=[" + PerfText.VsyncOn + "]" : "vsync=[" + PerfText.VsyncOff + "]";
                                r.Check(shown.Contains(label), "the tab shows the game's vertical sync " + want, shown);
                                r.Equal(want, QualitySettings.vSyncCount, "the game's vertical sync after the tab's refresh");
                            }
                        }
                        finally { QualitySettings.vSyncCount = keep; }
                        break;
                    }
                    case "copy":
                    {
                        string got = null;
                        var keep = PerfRecord.CopyText;
                        PerfRecord.CopyText = s => got = s;
                        Vector2 p = Px("Copy");
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(1);
                        Mouse("up", p.x, p.y); yield return Kit.Frames(2);
                        PerfRecord.CopyText = keep;
                        r.Check(got != null && got.Length > 200, "Copy report gives a text", got == null ? "nothing" : got.Length + " chars");
                        r.Check(O.Window.FrameState().Contains("copy=[" + PerfText.Copied), "the button says COPIED");
                        string user = Environment.UserName;
                        bool personal = got != null && (got.IndexOf(":\\", StringComparison.Ordinal) >= 0 || got.IndexOf("Users", StringComparison.OrdinalIgnoreCase) >= 0
                            || (user.Length > 0 && got.IndexOf(user, StringComparison.OrdinalIgnoreCase) >= 0));
                        r.Check(!personal, "the report has no personal path or name");
                        r.Info("REPORT\n" + got);
                        break;
                    }
                    case "record":
                    {
                        // record:<close|open>: real click on Record, the window closed or left open, then wait for SAVED.
                        Vector2 p = Px("Record");
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(1);
                        Mouse("up", p.x, p.y); yield return Kit.Frames(3);
                        r.Check(PerfRecord.Recording, "Record starts a recording", O.Window.FrameState());
                        yield return Kit.RealSeconds(2f);
                        r.Info("counting: " + O.Window.FrameState());
                        if (v == "close") { yield return Click(Px("Close")); yield return Kit.Frames(3); r.Info("window closed during the recording; timers " + PerfFrame.StateLine()); }
                        float until = Time.realtimeSinceStartup + 70f;
                        while (PerfRecord.Recording && Time.realtimeSinceStartup < until) yield return Kit.RealSeconds(1f);
                        r.Check(!PerfRecord.Recording && PerfRecord.SavedShown != null, "the recording is saved", PerfRecord.SavedShown ?? PerfRecord.Problem ?? "still recording");
                        if (!O.Window.Open) { yield return Click(MeterPx); yield return Kit.Frames(2); }
                        if (O.Window.Tab != 1) { Vector2 t1 = Px("Tab1"); yield return Click(t1); yield return Kit.Frames(2); }
                        r.Info("after: " + O.Window.FrameState());
                        string rdir = PerfRecord.Folder();
                        string[] files = Directory.Exists(rdir) ? Directory.GetFiles(rdir, "perf-*.txt") : new string[0];
                        r.Info("recordings in Gravitas Toolkit's folder (" + PerfRecord.Shown(rdir) + "): " + files.Length);
                        if (files.Length > 0) { Array.Sort(files); r.Info("NEWEST\n" + File.ReadAllText(files[files.Length - 1])); }
                        break;
                    }
                    case "timersoff":
                    {
                        // Waits until the timers are out (window closed, 20 s), and measures the closed cost again.
                        float until = Time.realtimeSinceStartup + 40f;
                        while (!PerfFrame.StateLine().StartsWith("stage=Off", StringComparison.Ordinal) && Time.realtimeSinceStartup < until) yield return Kit.RealSeconds(1f);
                        r.Check(PerfFrame.StateLine().StartsWith("stage=Off", StringComparison.Ordinal), "timers taken out after the window closed", PerfFrame.StateLine() + " owners: " + PerfFrame.Owners());
                        break;
                    }
                    case "live":
                    {
                        float until = Time.realtimeSinceStartup + 15f;
                        while (!PerfFrame.Live && Time.realtimeSinceStartup < until) yield return null;
                        r.Check(PerfFrame.Live, "timers live", PerfFrame.StateLine());
                        break;
                    }
                    case "fitall":
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            Vector2 tp = Px("Tab" + i);
                            yield return Click(tp); yield return Kit.Frames(3);
                            int bad = 0, n = 0;
                            foreach (var t in O.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
                            {
                                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                                n++;
                                t.ForceMeshUpdate();
                                var rect = t.rectTransform.rect;
                                bool over = t.isTextTruncated || t.preferredHeight > rect.height + 1f || (t.textWrappingMode == TMPro.TextWrappingModes.NoWrap && t.preferredWidth > rect.width + 1f);
                                if (over) { bad++; r.Info(string.Format(C, "  overflow tab {5}: [{0}] pref {1:F0}x{2:F0} box {3:F0}x{4:F0}", t.text, t.preferredWidth, t.preferredHeight, rect.width, rect.height, i)); }
                            }
                            r.Check(bad == 0, "tab " + i + ": all " + n + " visible texts fit", bad + " overflow; fit=" + O.Window.Fit.ToString("F3", C));
                        }
                        break;
                    }
                    case "exact":
                    {
                        // exact:<sub-ticks>: Moono has no Time.captureFramerate, so frames cannot be made equal. Instead, paused,
                        // with a fixed random seed, the game's own Game.SimEveryTick(1/60 s) runs that many sub-ticks inside one
                        // frame (whole native sim steps, every bucket group), then the colony is hashed. Run once with the Frame
                        // tab's timers live and once without, each on a fresh load of the same save: the hashes must agree.
                        int n = int.Parse(v, C);
                        Kit.Pause(); yield return Kit.Frames(3);
                        double g0 = GameSec();
                        int f0 = Time.frameCount;
                        UnityEngine.Random.InitState(12345);
                        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                        for (int i = 0; i < n; i++) Game.Instance.SimEveryTick(1f / 60f);
                        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        double g1 = GameSec();
                        string hash = ColonyHash();
                        r.Info(string.Format(C, "EXACT timersLive={0} subticks={1} sameFrame={2} gameAdvanced={3:R} took={4:F0}ms waitCallsThisFrame={5} {6} | {7}", PerfFrame.Live, n, Time.frameCount == f0, g1 - g0, ms,
                            PerfFrame.SlotCalls(), hash, PerfFrame.StateLine()));
                        break;
                    }
                    case "menu":
                        Kit.Pause();
                        yield return Kit.Frames(3);
                        PauseScreen.TriggerQuitGame();
                        yield return Kit.RealSeconds(5f);
                        break;
                    case "gcrate":
                    {
                        // Original player (Boehm, incremental): in how many frames does the collection count change?
                        float s = float.Parse(v, C);
                        int frames = 0, changed = 0, g = GC.CollectionCount(0), g0 = g;
                        int mem0 = PerfHitches.CauseTimes[(int)HitchCause.Memory];
                        float until = Time.realtimeSinceStartup + s;
                        while (Time.realtimeSinceStartup < until) { yield return null; frames++; int n = GC.CollectionCount(0); if (n != g) changed++; g = n; }
                        r.Info(string.Format(C, "GCRATE frames={0} framesWithCountChange={1} collections={2} maxGeneration={3} memoryHitches {4} -> {5} | {6}",
                            frames, changed, g - g0, GC.MaxGeneration, mem0, PerfHitches.CauseTimes[(int)HitchCause.Memory], PerfHitches.Summary()));
                        break;
                    }
                    case "foreign":
                    {
                        // Another mod's postfix on one timed method (Global.LateUpdate), on or off.
                        var h = new HarmonyLib.Harmony("OniTests.ForeignMod");
                        MethodInfo target = typeof(Global).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (v == "on") h.Patch(target, postfix: new HarmonyLib.HarmonyMethod(typeof(PerfMonitorTest).GetMethod(nameof(ForeignPostfix), BindingFlags.Static | BindingFlags.NonPublic)));
                        else h.Unpatch(target, HarmonyLib.HarmonyPatchType.All, "OniTests.ForeignMod");
                        var info = HarmonyLib.Harmony.GetPatchInfo(target);
                        r.Info("foreign " + v + ": owners of Global.LateUpdate = " + (info == null ? "none" : string.Join(",", new System.Collections.Generic.List<string>(info.Owners).ToArray())) + " | " + PerfFrame.StateLine());
                        break;
                    }
                    case "recstart":
                    {
                        Vector2 p = Px("Record");
                        Mouse("move", p.x, p.y); yield return Kit.Frames(2);
                        Mouse("down", p.x, p.y); yield return Kit.Frames(1);
                        Mouse("up", p.x, p.y); yield return Kit.Frames(3);
                        r.Check(PerfRecord.Recording, "Record starts a recording", O.Window.FrameState());
                        break;
                    }
                    case "recstate":
                        r.Info("RECSTATE recording=" + PerfRecord.Recording + " problem=" + (PerfRecord.Problem ?? "none") + " saved=" + (PerfRecord.SavedShown ?? "none") + " | " + PerfFrame.StateLine() + " owners: " + PerfFrame.Owners() + " colony=" + PerfTrack.InColony);
                        break;
                    case "lag":
                    {
                        // Does the engine's frame time arrive a frame late? A 300 ms sleep after Update (in this coroutine)
                        // in one frame; per frame: Time.unscaledDeltaTime against the Stopwatch time between two Updates.
                        var rows = new System.Collections.Generic.List<string>();
                        long last = 0; int sleptAt = -1;
                        System.Action probe = () =>
                        {
                            long t = System.Diagnostics.Stopwatch.GetTimestamp();
                            double sw = last == 0 ? 0 : (t - last) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                            last = t;
                            rows.Add(string.Format(C, "f{0} dt={1:F1} sw={2:F1}", Time.frameCount, Time.unscaledDeltaTime * 1000f, sw));
                        };
                        TickerEvent().AddEventHandler(null, probe);
                        try
                        {
                            yield return Kit.Frames(3);
                            sleptAt = Time.frameCount;
                            System.Threading.Thread.Sleep(300);
                            yield return Kit.Frames(5);
                        }
                        finally { TickerEvent().RemoveEventHandler(null, probe); }
                        r.Info("LAG slept in frame " + sleptAt + ": " + string.Join(" | ", rows.ToArray()));
                        break;
                    }
                    case "fg":
                    {
                        IntPtr h = GetForegroundWindow(); GetWindowThreadProcessId(h, out uint pid);
                        r.Info("FG game in front=" + (pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id) + " focused=" + Application.isFocused + " vsync=" + QualitySettings.vSyncCount + " " + Cam());
                        break;
                    }
                    default:
                        r.Check(false, "unknown step " + step);
                        break;
                }
            }
            }
            finally { if (osMode) OsReleaseAll(); }
            r.Summary();
        }
    }
}
