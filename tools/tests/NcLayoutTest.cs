// New colony window: layout checks after the owner's first look on the original player (2026-11-23). Main menu only.
// arg: ';'-separated steps.
//   scale:<f>      sets the game's UI scale (every KCanvasScaler.SetUserScale, as the options screen does; not saved)
//   open           opens the window (New Game)
//   radius:<n>     sets the starmap radius (no undo step)
//   baselines      the toolbar's and the footer's one-line labels share one baseline each (text line metrics, world space)
//   help           pointing at a "?" opens its popover, leaving closes it, a click pins it, a second click closes it
//   stepper        the geysers sheet's random-geysers stepper: + steps and the sheet keeps it, holding + repeats in place and
//                  commits once on release, a click on the number types it (put back to its value at the end)
//   view:<name>    shows a sheet for a screenshot: card, size, showers, traits, geysers, lmadd, settings, content, stories, style, poiadd, poicard
//   shut           closes any sheet; close closes the window
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.NewColony.Ui;
using OniKit.Ui;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class NcLayoutTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("NcLayout " + arg, output);
            foreach (string raw in (arg ?? "").Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                r.Info("> " + step);
                NcWindow win = NcWindow.Current;
                switch (name)
                {
                    case "scale":
                        foreach (KCanvasScaler s in Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(float.Parse(rest));
                        yield return Kit.Frames(5);
                        r.Info("UI scale " + rest);
                        break;
                    case "open":
                        if (win == null) MainMenu.Instance.NewGame();
                        yield return Kit.Frames(10);
                        r.Check(NcWindow.Current != null, "window open");
                        break;
                    case "radius":
                        win.Setup.Radius = int.Parse(rest);
                        win.Service.Refresh(win.Setup);
                        win.Redraw();
                        yield return Kit.Frames(3);
                        r.Info("radius " + win.Setup.Radius + ", hex size " + win.Map.HexSize.ToString("F1"));
                        break;
                    case "baselines":
                        Baselines(r, win, "Toolbar");
                        Baselines(r, win, "Footer");
                        break;
                    case "help":
                        yield return Help(r, win);
                        break;
                    case "stepper":
                        yield return Stepper(r, win);
                        break;
                    case "view":
                        Show(win, rest);
                        yield return Kit.Frames(5);
                        break;
                    case "shut":
                        win.Popover.Close();
                        win.Modal.Close();
                        yield return Kit.Frames(2);
                        break;
                    case "close":
                        win.Close();
                        yield return Kit.Frames(2);
                        break;
                    default:
                        r.Check(false, "unknown step " + name);
                        break;
                }
            }
            r.Summary();
        }

        private static void Show(NcWindow win, string view)
        {
            win.Popover.Close();
            int start = win.Setup.StartIndex;
            switch (view)
            {
                case "card": win.Cards.OpenAsteroid(start); break;
                case "settings": win.Panels.OpenGameSettings(); break;
                case "content": win.Panels.OpenContent(); break;
                case "stories": win.Panels.OpenStories(); break;
                case "style": win.Panels.OpenStyle(); break;
                case "poiadd": win.Panels.OpenPoiChooser(null); break;
                case "poicard": win.Panels.OpenPoiCard(win.Setup.Pois.FindIndex(p => p.Type.StartsWith("HarvestableSpacePOI_"))); break;
                default:
                    win.Cards.OpenAsteroid(start);
                    win.Cards.OpenPicker(view);
                    break;
            }
        }

        /// <summary>Baselines of the one-line labels directly in a bar (not inside sheets), grouped by font size.</summary>
        private static void Baselines(Report r, NcWindow win, string bar)
        {
            Transform root = win.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == bar);
            if (!r.Require(root != null, bar + " found")) return;
            var lines = new List<KeyValuePair<string, float>>();
            foreach (LocText t in root.GetComponentsInChildren<LocText>())
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.rectTransform.rect.height < 20f) continue;
                t.ForceMeshUpdate();
                if (t.textInfo.lineCount != 1) continue;
                float baseline = t.transform.TransformPoint(new Vector3(0f, t.textInfo.lineInfo[0].baseline, 0f)).y;
                lines.Add(new KeyValuePair<string, float>(t.text + " (" + t.fontSize + ")", baseline));
            }
            r.Info(bar + ": " + string.Join(", ", lines.Select(l => l.Key + " " + l.Value.ToString("F1")).ToArray()));
            // One baseline per font size; labels of the main row (13 px) must agree to a pixel.
            foreach (var group in lines.GroupBy(l => l.Key.Substring(l.Key.LastIndexOf('('))))
            {
                float min = group.Min(l => l.Value);
                float max = group.Max(l => l.Value);
                r.Check(max - min <= 1.01f, bar + " labels at " + group.Key + " share a baseline", "spread " + (max - min).ToString("F2") + " px");
            }
        }

        private static UiStepper FindStepper(NcWindow win) => win.Modal.Body.GetComponentsInChildren<UiStepper>().FirstOrDefault();

        private static IEnumerator Stepper(Report r, NcWindow win)
        {
            win.Cards.OpenAsteroid(win.Setup.StartIndex);
            win.Cards.OpenPicker("geysers");
            yield return Kit.Frames(4);
            UiStepper s = FindStepper(win);
            if (!r.Require(s != null, "a stepper on the geysers sheet")) yield break;
            int start = s.Value;
            s.Press(1);
            yield return Kit.Frames(3);
            r.Equal(start + 1, FindStepper(win).Value, "+ steps, the rebuilt sheet keeps it");
            s = FindStepper(win);
            UiStepper held = s;
            GameObject plus = s.transform.Find("Plus").gameObject;
            PointerEventData e = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(plus, e, ExecuteEvents.pointerDownHandler);
            yield return Kit.RealSeconds(1.5f);
            yield return Kit.Frames(3);
            int during = held.Value;
            r.AtLeast(start + 3, during, "holding + repeats");
            r.Check(held != null && FindStepper(win) == held, "the sheet is not rebuilt while + is held");
            ExecuteEvents.Execute(plus, e, ExecuteEvents.pointerUpHandler);
            yield return Kit.Frames(3);
            r.Equal(during, FindStepper(win).Value, "release keeps the held value");
            s = FindStepper(win);
            s.transform.Find("Value").GetComponent<UiPointer>().Clicked();
            yield return Kit.Frames(2);
            TMPro.TMP_InputField input = s.GetComponentInChildren<TMPro.TMP_InputField>(true);
            r.Check(input != null && input.gameObject.activeSelf, "a click on the number opens the field");
            input.text = start.ToString();
            input.onSubmit.Invoke(input.text);
            yield return Kit.Frames(3);
            r.Equal(start, FindStepper(win).Value, "the typed number is kept");
            win.Modal.Close();
            yield return Kit.Frames(2);
        }

        private static IEnumerator Help(Report r, NcWindow win)
        {
            // The game settings sheet has a "?" on every setting.
            win.Panels.OpenGameSettings();
            yield return Kit.Frames(2);
            UiInline help = win.GetComponentsInChildren<UiInline>(true).FirstOrDefault(h => h.name == "Help" && h.isActiveAndEnabled);
            if (!r.Require(help != null, "a \"?\" in the window")) yield break;
            PointerEventData e = new PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            ExecuteEvents.Execute(help.gameObject, e, ExecuteEvents.pointerEnterHandler);
            yield return Kit.Frames(2);
            r.Check(win.Popover.IsOpen && !win.Popover.Pinned, "pointing opens the explanation (not pinned)");
            ToolTip tip = help.GetComponent<ToolTip>();
            r.Check(tip == null || string.IsNullOrEmpty(tip.GetMultiString(0)), "no tooltip about the button itself");
            ExecuteEvents.Execute(help.gameObject, e, ExecuteEvents.pointerExitHandler);
            yield return Kit.RealSeconds(0.4f);
            r.Check(!win.Popover.IsOpen, "leaving the \"?\" closes it");
            ExecuteEvents.Execute(help.gameObject, e, ExecuteEvents.pointerEnterHandler);
            yield return Kit.Frames(2);
            help.GetComponent<UiInline>().OnClick?.Invoke();
            ExecuteEvents.Execute(help.gameObject, e, ExecuteEvents.pointerExitHandler);
            yield return Kit.RealSeconds(0.4f);
            r.Check(win.Popover.IsOpen && win.Popover.Pinned, "a click pins it; it stays when the pointer leaves");
            help.GetComponent<UiInline>().OnClick?.Invoke();
            yield return Kit.Frames(2);
            r.Check(!win.Popover.IsOpen, "a second click closes it");
            win.Panels.Cancel();
        }
    }
}
