// Screenshots of the windows drawn with the shared UI kit (Core/Ui), for before/after comparisons of a kit change.
// Files: <Kit.StateDir>\uikit\<view>_<width>x<height>_<scale %>.png. ';'-separated steps:
//   scale:<f>   sets the game's UI scale (every KCanvasScaler.SetUserScale; not saved)
//   nc          main menu: New colony main view, the asteroid card (a modal), the geysers sheet (steppers), its "?"
//               popover pinned, the More menu
//   dupe        colony start: the Duplicant customiser, the points stepper open, the "?" ledger, the stress popover
//   bp          in a colony, temporary library: the Blueprints selector, its Sort menu, the Move and Import dialogs,
//               the viewer
//   perf        the Performance window (option on for the step, then back)
// Buttons are pressed by object name through their "Press" method or "OnClick" field, so the file builds against
// any version of the kit.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.Blueprints.Ui;
using GravitasToolkit.Features.DupeGeneration.Ui;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Features.PerfMonitor;
using UnityEngine;

namespace OniTests
{
    public static class UiKitShots
    {
        private static float scale = 1f;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("UiKitShots " + arg, output);
            foreach (string step in arg.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = step.Split(new[] { ':' }, 2);
                IEnumerator body = null;
                switch (p[0])
                {
                    case "scale": body = Scale(r, p[1]); break;
                    case "nc": body = Nc(r); break;
                    case "dupe": body = Dupe(r); break;
                    case "bp": body = Bp(r); break;
                    case "perf": body = Perf(r); break;
                    default: r.Check(false, "unknown step " + step); break;
                }
                if (body != null)
                {
                    yield return body;
                }
            }
            r.Summary();
        }

        private static IEnumerator Nc(Report r)
        {
            ColonyService service = NewColonyFeature.Service;
            if (!r.Require(MainMenu.Instance != null && service != null, "main menu, New colony on"))
            {
                yield break;
            }
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            GravitasToolkit.Features.NewColony.Ui.NcWindow.Show(service, service.CreateFromCurrentSettings());
            yield return Kit.Frames(8);
            NcWindow win = NcWindow.Current;
            if (!r.Require(win != null, "window open"))
            {
                yield break;
            }
            try
            {
                yield return Shot(r, "nc_main");
                Press(r, win.transform, "More");
                yield return Kit.Frames(4);
                yield return Shot(r, "nc_menu");
                win.Menu.Close();
                int start = win.Setup.StartIndex;
                win.Cards.OpenAsteroid(start);
                yield return Kit.Frames(5);
                yield return Shot(r, "nc_modal");
                win.Cards.OpenPicker("geysers");
                yield return Kit.Frames(5);
                yield return Shot(r, "nc_geysers");
                Press(r, win.Modal.transform, "Help");
                yield return Kit.Frames(4);
                yield return Shot(r, "nc_help");
                win.Popover.Close();
                win.Modal.Close();
            }
            finally
            {
                NcWindow.Current?.Close();
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator Dupe(Report r)
        {
            CharacterContainer card = CharacterContainer.containers?.FirstOrDefault(c => c != null && c.stats != null && c.isActiveAndEnabled
                && c.stats.personality.model != GameTags.Minions.Models.Bionic);
            if (!r.Require(card != null, "a standard selection card"))
            {
                yield break;
            }
            DupeEditor.Open(card);
            yield return Kit.Frames(8);
            DupeEditor ed = DupeEditor.Current;
            if (!r.Require(ed != null, "customiser open"))
            {
                yield break;
            }
            try
            {
                yield return Shot(r, "dupe_editor");
                ed.SetPointsOpen(true);
                yield return Kit.Frames(3);
                yield return Shot(r, "dupe_stepper");
                ed.SetPointsOpen(false);
                ed.TogglePopover(DupePopoverKind.Breakdown, (RectTransform)ed.HelpButton.transform, true);
                yield return Kit.Frames(3);
                yield return Shot(r, "dupe_ledger");
                ed.ClosePopover();
                if (ed.StressSlot != null && !ed.StressSlot.Fixed)
                {
                    ed.TogglePopover(DupePopoverKind.Stress, (RectTransform)ed.StressSlot.transform, true);
                    yield return Kit.Frames(3);
                    yield return Shot(r, "dupe_popover");
                    ed.ClosePopover();
                }
            }
            finally
            {
                DupeEditor.Current?.Close();
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator Bp(Report r)
        {
            foreach (StoryMessageScreen story in UnityEngine.Object.FindObjectsOfType<StoryMessageScreen>())
            {
                story.button.SignalClick(KKeyCode.Mouse0);
                yield return Kit.RealSeconds(3f);
            }
            string temp = Path.Combine(Kit.StateDir, "uikitbp");
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, true);
            }
            Directory.CreateDirectory(temp);
            BlueprintLibrary.UseRootForTests(temp);
            try
            {
                BlueprintLibrary.CreateFolder(BlueprintLibrary.Root, "Base", out LibraryFolder folder);
                Blueprint bp = new Blueprint { Name = "Lock", Creator = "Tester", Width = 3, Height = 4, SavedCycle = 1 };
                for (int x = 0; x < 3; x++)
                {
                    bp.Parts.Add(new BlueprintPart { PrefabId = "Tile", X = x, Y = 0, Materials = new[] { "Granite" } });
                    bp.Parts.Add(new BlueprintPart { PrefabId = "Tile", X = x, Y = 3, Materials = new[] { "Granite" } });
                }
                bp.Parts.Add(new BlueprintPart { PrefabId = "Door", X = 1, Y = 1, Materials = new[] { "Granite" } });
                bp.Touch();
                BlueprintLibrary.Save(BlueprintLibrary.Root, "Lock", bp, out LibraryEntry entry);
                BlueprintLibrary.Save(folder, "Start room", bp, out _);
                BpHost.Expanded.Add("Base");
                BpHost.ShowSelector();
                yield return Kit.Frames(6);
                if (!r.Require(BpHost.SelectorVisible, "selector shown"))
                {
                    yield break;
                }
                yield return Shot(r, "bp_selector");
                Press(r, BpHost.Root, "Sort");
                yield return Kit.Frames(4);
                yield return Shot(r, "bp_menu");
                BpHost.Menu?.Close();
                BpDialogs.ShowMove(BlueprintLibrary.Find("Lock" + BlueprintFormat.FileSuffix));
                yield return Kit.Frames(4);
                yield return Shot(r, "bp_dialog_move");
                BpHost.Dialog?.Close();
                BpDialogs.ShowImport(BlueprintLibrary.Root);
                yield return Kit.Frames(4);
                yield return Shot(r, "bp_dialog_import");
                BpHost.Dialog?.Close();
                BpHost.OpenBlueprint(entry);
                yield return Kit.Frames(8);
                yield return Shot(r, "bp_viewer");
            }
            finally
            {
                BpHost.CloseAll();
                BlueprintLibrary.UseRootForTests(null);
            }
            // The toolbar button goes with CloseAll; a new one once the old one is really gone.
            yield return Kit.Frames(2);
            BpHost.CreateToolbarButton(ToolMenu.Instance);
            yield return Kit.Frames(3);
        }

        private static IEnumerator Perf(Report r)
        {
            Options options = Options.Instance;
            bool wasOn = options.PerfMonitor;
            options.PerfMonitor = true;
            FeatureRegistry.ApplyOptions();
            yield return Kit.Frames(6);
            Kit.Unpause();
            yield return Kit.RealSeconds(1.5f);
            Kit.Pause();
            try
            {
                PerfOverlay o = PerfOverlay.Current != null ? PerfOverlay.Current : PerfOverlay.Create();
                if (!r.Require(o != null, "performance window built"))
                {
                    yield break;
                }
                o.Window.Show();
                o.Window.ClickTab(0);
                yield return Kit.Frames(6);
                yield return Shot(r, "perf_window");
            }
            finally
            {
                PerfOverlay.Current?.Window?.Close();
                options.PerfMonitor = wasOn;
                FeatureRegistry.ApplyOptions();
            }
            yield return Kit.Frames(3);
        }

        /// <summary>Clicks the first active object of that name under root: its "Press" method, else its "OnClick" delegate.</summary>
        private static void Press(Report r, Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
            {
                if (t.name != name)
                {
                    continue;
                }
                foreach (MonoBehaviour b in t.GetComponents<MonoBehaviour>())
                {
                    MethodInfo press = b.GetType().GetMethod("Press", Type.EmptyTypes);
                    if (press != null)
                    {
                        press.Invoke(b, null);
                        return;
                    }
                    FieldInfo click = b.GetType().GetField("OnClick");
                    if (click != null && click.GetValue(b) is System.Action action)
                    {
                        action();
                        return;
                    }
                }
            }
            r.Check(false, "found a button " + name + " to press");
        }

        private static IEnumerator Scale(Report r, string value)
        {
            scale = float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>())
            {
                s.SetUserScale(scale);
            }
            yield return Kit.Frames(6);
        }

        private static IEnumerator Shot(Report r, string name)
        {
            yield return Kit.Frames(4);
            string dir = Path.Combine(Kit.StateDir, "uikit");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + "_" + Screen.width + "x" + Screen.height + "_" + Mathf.RoundToInt(scale * 100f) + ".png");
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            Type type = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            MethodInfo capture = type?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
            if (!r.Check(capture != null, "ScreenCapture.CaptureScreenshot found"))
            {
                yield break;
            }
            capture.Invoke(null, new object[] { path });
            bool[] done = { false };
            yield return Kit.Until(() => File.Exists(path) && new FileInfo(path).Length > 0, 10f, done);
            yield return Kit.Frames(2);
            r.Check(done[0], "screenshot " + name, path);
        }
    }
}
