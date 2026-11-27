// VsyncSetting: the Vertical Sync toggle in the game's Graphics options, driven with real pointer input through Moono's
// input feed (launch with -LockInput). Screenshots go to <StateDir>\vsyncshots\<name>.png.
// arg: steps separated by ';'
//   fresh      nothing chosen yet: no VsyncSettingOn in the options file or in memory, no "vertical sync ... as set" log line
//   open       Esc menu > Options > Graphics, through the game's own buttons
//   look       the toggle sits right after Low Resolution Textures, styled like it (font, size, colour, height, width,
//              states, sprite), below it without overlap, label and tooltip set
//   click:<0|1> a real click on the toggle; it then shows <n>, QualitySettings.vSyncCount is <n>, the file holds the choice
//   started:<0|1> the choice made before this launch was applied at start (vSyncCount, log line)
//   offstart   the option was off at load: vSyncCount is not the stored choice, no log line, no toggle
//   offlive    turning the option off with the screen open removes the toggle and gives back the game's value
//   onlive     turning it back on puts the toggle back and applies the choice again
//   lowres     Low Resolution Textures switched through the screen's Apply keeps the choice (a quality level brings its own vsync)
//   hover:<name> pointer over the toggle, screenshot with its tooltip
//   frametip[:keep|name] the Performance window's Frame tab: vertical sync row read only, the row says Options > Graphics
//              (keep: window left open)
//   scale:<f> | shot:<name> | wait:<s> | close
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using GravitasToolkit.Features.PerfMonitor;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ToolkitTests
{
    public static class VsyncSettingTest
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static object feed;
        static System.Reflection.MethodInfo fMoved, fDown, fUp;
        static Type fMods;

        static bool EnsureFeed()
        {
            if (feed != null) return true;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = a.GetType("OniMoono.Desktop.InputStateFeed", false);
                if (t == null) continue;
                feed = Activator.CreateInstance(t, true);
                fMoved = t.GetMethod("MouseMoved"); fDown = t.GetMethod("MouseDown"); fUp = t.GetMethod("MouseUp");
                fMods = fDown.GetParameters()[1].ParameterType;
                return true;
            }
            return false;
        }

        /// <summary>x, y: screen pixels from the top left.</summary>
        static void Mouse(string what, Vector2 p)
        {
            fMoved.Invoke(feed, new object[] { new Vector2(p.x, Screen.height - 1f - p.y) });
            if (what == "down") fDown.Invoke(feed, new object[] { 0, Enum.ToObject(fMods, 0), p });
            else if (what == "up") fUp.Invoke(feed, new object[] { 0, Enum.ToObject(fMods, 0), p });
        }

        static IEnumerator Click(Vector2 p)
        {
            Mouse("move", p); yield return Kit.Frames(3);
            Mouse("down", p); yield return Kit.Frames(2);
            Mouse("up", p); yield return Kit.Frames(3);
        }

        static Rect ScreenRect(RectTransform t)
        {
            var c = new Vector3[4];
            t.GetWorldCorners(c);
            Canvas canvas = t.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return new Rect(a.x, Screen.height - b.y, b.x - a.x, b.y - a.y);
        }

        static Vector2 Centre(Component c) => ScreenRect((RectTransform)c.transform).center;

        static void Shot(string path)
        {
            Type t = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { t = a.GetType("UnityEngine.ScreenCapture", false); if (t != null) break; }
            t.GetMethod("CaptureScreenshot", new[] { typeof(string) }).Invoke(null, new object[] { path });
        }

        static GraphicsOptionsScreen Screen_ => UnityEngine.Object.FindObjectOfType<GraphicsOptionsScreen>();

        static MultiToggle Ours()
        {
            var s = Screen_;
            if (s == null) return null;
            foreach (MultiToggle m in s.GetComponentsInChildren<MultiToggle>(true)) if (m.name == "VsyncToggle") return m;
            return null;
        }

        static string Stored()
        {
            string path = Kit.GravitasToolkitConfig;
            if (!File.Exists(path)) return "no file";
            foreach (string line in File.ReadAllLines(path)) if (line.Contains("\"VsyncSettingOn\"")) return line.Trim();
            return "absent";
        }

        static bool LogHasApply()
        {
            try
            {
                using (var fs = new FileStream(Kit.PlayerLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var rd = new StreamReader(fs))
                    return rd.ReadToEnd().Contains("as set in the Graphics options");
            }
            catch (Exception) { return false; }
        }

        static IEnumerator Button(KButtonMenu menu, string label, Report r)
        {
            foreach (KButton b in menu.GetComponentsInChildren<KButton>(true))
            {
                LocText t = b.GetComponentInChildren<LocText>();
                if (t != null && t.text == label && b.gameObject.activeInHierarchy)
                {
                    yield return Click(Centre(b));
                    yield return Kit.Frames(10);
                    yield break;
                }
            }
            r.Check(false, "button '" + label + "' found in " + menu.GetType().Name);
        }

        static string Style(LocText t) =>
            t == null ? "none" : t.font.name + "/" + t.fontSize.ToString("0.#", C) + "/" + t.color + "/" + t.fontStyle;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("VsyncSetting", output);
            if (!r.Require(EnsureFeed(), "Moono input feed found")) { r.Summary(); yield break; }
            string dir = Path.Combine(Kit.StateDir, "vsyncshots");
            Directory.CreateDirectory(dir);
            var feature = Kit.Feature("VsyncSetting");
            r.Info("feature active=" + feature.Active + " broken=" + feature.Broken + " stored=" + Stored() + " vSyncCount=" + QualitySettings.vSyncCount
                + " quality=" + QualitySettings.GetQualityLevel() + " " + PerfEnvironment.VsyncSources());
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                string v = step.Contains(":") ? step.Substring(step.IndexOf(':') + 1) : "";
                string verb = step.Contains(":") ? step.Substring(0, step.IndexOf(':')) : step;
                r.Info("== " + step);
                switch (verb)
                {
                    case "fresh":
                        r.Equal("absent or no file", Stored() == "absent" || Stored() == "no file" ? "absent or no file" : Stored(), "nothing stored before the first click");
                        r.Check(!GravitasToolkit.Core.Options.Instance.VsyncSettingOn.HasValue, "no choice in memory");
                        r.Check(!LogHasApply(), "nothing applied at start");
                        break;
                    case "open":
                    {
                        if (Screen_ != null) break;
                        Kit.Pause();
                        PauseScreen.Instance.Show(true);
                        yield return Kit.Frames(10);
                        yield return Button(PauseScreen.Instance, STRINGS.UI.FRONTEND.PAUSE_SCREEN.OPTIONS, r);
                        var options = UnityEngine.Object.FindObjectOfType<OptionsMenuScreen>();
                        if (!r.Require(options != null, "Options screen open")) break;
                        yield return Button(options, STRINGS.UI.FRONTEND.OPTIONS_SCREEN.GRAPHICS, r);
                        yield return Kit.Frames(10);
                        r.Check(Screen_ != null, "Graphics options open");
                        break;
                    }
                    case "close":
                    {
                        var s = Screen_;
                        if (s != null) s.OnDone();
                        yield return Kit.Frames(5);
                        var options = UnityEngine.Object.FindObjectOfType<OptionsMenuScreen>();
                        if (options != null) options.Deactivate();
                        yield return Kit.Frames(5);
                        PauseScreen.Instance.Show(false);
                        yield return Kit.Frames(5);
                        break;
                    }
                    case "look":
                    {
                        var s = Screen_;
                        MultiToggle ours = Ours(), low = s == null ? null : s.lowResToggle;
                        if (!r.Require(ours != null && low != null, "toggle and its neighbour present")) break;
                        Transform lowRow = low.transform.parent.parent, ourRow = ours.transform.parent.parent;
                        r.Equal(lowRow.parent, ourRow.parent, "row in the same section as Low Resolution Textures");
                        r.Equal(lowRow.GetSiblingIndex() + 1, ourRow.GetSiblingIndex(), "row right after Low Resolution Textures");
                        LocText lt = ours.GetComponentInChildren<LocText>(), nt = low.GetComponentInChildren<LocText>();
                        r.Equal((string)GravitasToolkit.Features.VsyncSetting.Label, lt.text, "label");
                        r.Equal(Style(nt), Style(lt), "label font/size/colour/style");
                        Rect a = ScreenRect((RectTransform)low.transform), b = ScreenRect((RectTransform)ours.transform);
                        r.Near(a.height, b.height, 0.5f, "height (px)");
                        Rect ca = ScreenRect((RectTransform)low.toggle_image.transform), cb = ScreenRect((RectTransform)ours.toggle_image.transform);
                        r.Near(ca.width, cb.width, 0.5f, "checkbox width (px)");
                        r.Near(ca.height, cb.height, 0.5f, "checkbox height (px)");
                        r.Near(a.x, b.x, 0.5f, "left edge (px)");
                        Rect fa = ScreenRect((RectTransform)s.fullscreenToggle.transform);
                        r.Near(a.y - fa.y, b.y - a.y, 0.5f, "row pitch like Fullscreen to Low Resolution Textures (px)");
                        r.Equal(low.states.Length, ours.states.Length, "toggle states");
                        r.Equal(low.toggle_image.sprite == null ? "-" : low.toggle_image.sprite.name, ours.toggle_image.sprite == null ? "-" : ours.toggle_image.sprite.name, "sprite (same state)");
                        r.Equal(low.play_sound_on_click, ours.play_sound_on_click, "click sound");
                        Transform next = ourRow.parent.childCount > ourRow.GetSiblingIndex() + 1 ? ourRow.parent.GetChild(ourRow.GetSiblingIndex() + 1) : null;
                        if (next != null && next.gameObject.activeInHierarchy && next is RectTransform nr)
                        {
                            Rect n = ScreenRect(nr);
                            r.AtLeast(b.yMax - 0.5f, n.y, "next row (" + next.name + ") below the toggle");
                        }
                        Rect panel = ScreenRect((RectTransform)s.transform);
                        r.Info("rows full=" + fa + " low=" + a + " ours=" + b + " screen=" + panel);
                        r.AtMost(Screen.height, panel.yMax, "screen bottom inside the window (px)");
                        ToolTip lowTip = low.GetComponentInChildren<ToolTip>();
                        r.Info("Low Resolution Textures tooltip: " + (TipText(lowTip)));
                        ToolTip tip = ours.GetComponent<ToolTip>();
                        r.Check(TipText(tip) == GravitasToolkit.Features.VsyncSetting.Tooltip, "tooltip", TipText(tip));
                        r.Equal(QualitySettings.vSyncCount > 0 ? 1 : 0, ours.CurrentState, "shows the vertical sync in effect");
                        break;
                    }
                    case "click":
                    {
                        MultiToggle ours = Ours();
                        if (!r.Require(ours != null, "toggle present")) break;
                        int want = int.Parse(v, C);
                        yield return Click(Centre(ours));
                        yield return Kit.Frames(5);
                        r.Equal(want, ours.CurrentState, "toggle state after click");
                        r.Equal(want, QualitySettings.vSyncCount, "QualitySettings.vSyncCount after click");
                        r.Equal("\"VsyncSettingOn\": " + (want == 1 ? "true" : "false") + ",", Stored().TrimEnd(',') + ",", "options file");
                        break;
                    }
                    case "started":
                    {
                        int want = int.Parse(v, C);
                        r.Equal(want, QualitySettings.vSyncCount, "vSyncCount at start");
                        r.Check(LogHasApply(), "applied at start (log line)");
                        break;
                    }
                    case "offstart":
                    {
                        bool? stored = GravitasToolkit.Core.Options.Instance.VsyncSettingOn;
                        r.Check(!feature.Active, "feature off at load");
                        r.Check(stored.HasValue, "a choice is stored", Stored());
                        r.Check(!LogHasApply(), "nothing applied at start (no log line)");
                        r.Info("stored=" + stored + " vSyncCount=" + QualitySettings.vSyncCount);
                        break;
                    }
                    case "notoggle":
                        r.Check(Screen_ != null && Ours() == null, "Graphics options open without the toggle");
                        break;
                    case "offlive":
                    case "onlive":
                    {
                        bool on = verb == "onlive";
                        int before = QualitySettings.vSyncCount;
                        GravitasToolkit.Core.Options.Instance.VsyncSetting = on;
                        GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
                        yield return Kit.Frames(5);
                        r.Equal(on, Ours() != null, "toggle present");
                        r.Info("vSyncCount " + before + " -> " + QualitySettings.vSyncCount + " stored=" + Stored());
                        if (on)
                        {
                            bool? s = GravitasToolkit.Core.Options.Instance.VsyncSettingOn;
                            if (s.HasValue) r.Equal(s.Value ? 1 : 0, QualitySettings.vSyncCount, "choice applied again");
                        }
                        else if (v.Length > 0)
                        {
                            r.Equal(int.Parse(v, C), QualitySettings.vSyncCount, "the game's own value back");
                        }
                        break;
                    }
                    case "lowres":
                    {
                        var s = Screen_;
                        MultiToggle ours = Ours();
                        if (!r.Require(s != null && ours != null, "screen and toggle")) break;
                        int want = QualitySettings.vSyncCount;
                        int level = QualitySettings.GetQualityLevel();
                        foreach (int pass in new[] { 0, 1 })
                        {
                            yield return Click(Centre(s.lowResToggle));
                            yield return Click(Centre(s.applyButton));
                            yield return Kit.Frames(10);
                            var dlg = UnityEngine.Object.FindObjectOfType<ConfirmDialogScreen>();
                            if (dlg != null) { dlg.OnSelect_OK(); yield return Kit.Frames(10); }
                            r.Info("pass " + pass + ": quality " + QualitySettings.GetQualityLevel() + " vSyncCount " + QualitySettings.vSyncCount);
                            r.Equal(want, QualitySettings.vSyncCount, "vertical sync kept after the quality level changed (pass " + pass + ")");
                        }
                        r.Equal(level, QualitySettings.GetQualityLevel(), "quality level back");
                        break;
                    }
                    case "hover":
                    {
                        MultiToggle ours = Ours();
                        if (!r.Require(ours != null, "toggle present")) break;
                        Mouse("move", Centre(ours.toggle_image));
                        yield return Kit.RealSeconds(1.5f);
                        string path = Path.Combine(dir, v + ".png");
                        Shot(path);
                        yield return Kit.Frames(8);
                        r.Info("shot " + path);
                        Mouse("move", new Vector2(5f, 5f));
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "frametip":
                    {
                        if (PerfOverlay.Current == null || !PerfOverlay.Current.WindowOpen) PerfOverlay.ToggleFromMeter();
                        yield return Kit.Frames(3);
                        var o = PerfOverlay.Current;
                        if (!r.Require(o != null && o.WindowOpen, "Performance window open")) break;
                        o.Window.SetTab(1);
                        yield return Kit.RealSeconds(1.2f);
                        LocText label = null, where = null;
                        string want = string.Format(PerfText.VsyncWhere, (string)STRINGS.UI.FRONTEND.PAUSE_SCREEN.OPTIONS, (string)STRINGS.UI.FRONTEND.OPTIONS_SCREEN.GRAPHICS);
                        foreach (LocText t in o.GetComponentsInChildren<LocText>(true))
                        {
                            if (t.text == PerfText.VsyncLabel) label = t;
                            if (t.text == want) where = t;
                        }
                        if (!r.Require(label != null, "vertical sync row")) break;
                        r.Check(where != null && where.gameObject.activeInHierarchy, "the row says where to change it", want);
                        if (where != null)
                        {
                            Rect wr = ScreenRect(where.rectTransform), lr = ScreenRect(label.rectTransform);
                            r.Near(lr.center.y, wr.center.y, 1f, "hint on the row's line (px)");
                            r.Check(!where.isTextOverflowing, "hint not cut", "font size " + where.fontSize.ToString(C));
                        }
                        r.Check(o.GetComponentsInChildren<MultiToggle>(true).Length == 0 && FindNamed(o.transform, "Vsync") == null, "no switch on the Frame tab");
                        string path = Path.Combine(dir, "frametip" + (v.Length > 0 && v != "keep" ? "-" + v : "") + ".png");
                        Shot(path);
                        yield return Kit.Frames(8);
                        r.Info("shot " + path);
                        if (v == "keep") break;
                        PerfOverlay.ToggleFromMeter();
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "scale":
                        foreach (KCanvasScaler sc in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) sc.SetUserScale(float.Parse(v, C));
                        yield return Kit.Frames(10);
                        break;
                    case "shot":
                    {
                        string path = Path.Combine(dir, v + ".png");
                        Shot(path);
                        yield return Kit.Frames(8);
                        r.Info("shot " + path);
                        break;
                    }
                    case "wait":
                        yield return Kit.RealSeconds(float.Parse(v, C));
                        break;
                    default:
                        r.Check(false, "known step", step);
                        break;
                }
            }
            r.Summary();
        }

        static string TipText(ToolTip t) => t == null ? "none" : t.multiStringCount == 0 ? "empty" : t.GetMultiString(0);

        static Transform FindNamed(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}
