// New colony: the count sliders over the starmap and the footer's presets. Main menu only (Spaced Out). arg: ';'-separated steps.
//   open      opens the window (New Game)
//   sliders   asteroid and point of interest counts: reach the value, keep the start, landmarks and the Tear, one undo step each,
//             edited asteroids removed last; radius through the same path; values wait for Apply, one step for all three
//   presets   save, list, load (seed kept), rename, delete with Undo, import; files in a temporary folder
//   shots     screenshots: count panel open and waiting, point of interest tab, More menu, asteroid size, presets list,
//             save, import (to <Kit.StateDir>\ncshots)
//   close     closes the window
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using OniKit.Ui;
using TMPro;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class NcSlidersPresetsTest
    {
        private static NcWindow Win => NcWindow.Current;

        private static IColonySetupService S => Win.Service;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("NcSlidersPresets " + arg, output);
            string folder = Path.Combine(Path.GetTempPath(), "gt-colony-presets-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            FieldInfo rootField = typeof(ColonyPresets).GetField("rootPath", BindingFlags.NonPublic | BindingFlags.Static);
            object savedRoot = rootField.GetValue(null);
            rootField.SetValue(null, folder);
            try
            {
                foreach (string raw in (arg ?? "").Split(';'))
                {
                    string step = raw.Trim();
                    if (step.Length == 0) continue;
                    r.Info("> " + step);
                    IEnumerator body = null;
                    try
                    {
                        switch (step)
                        {
                            case "open":
                                if (Win == null) MainMenu.Instance.NewGame();
                                break;
                            case "sliders": Sliders(r); break;
                            case "presets": body = Presets(r, folder); break;
                            case "shots": body = Shots(r); break;
                            case "close": Win?.Close(); break;
                            default: r.Check(false, "unknown step " + step); break;
                        }
                    }
                    catch (Exception e)
                    {
                        r.Check(false, step + " threw", e.ToString());
                    }
                    if (body != null) yield return body;
                    yield return Kit.Frames(5);
                    if (step == "open") r.Check(Win != null, "window open");
                }
            }
            finally
            {
                rootField.SetValue(null, savedRoot);
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception) { }
            }
            r.Summary();
        }

        private static int Count(string which) => which == "asteroids" ? Win.Setup.Asteroids.Count : S.MapPoiCount(Win.Setup);

        private static List<string> AllLandmarks(ColonySetup setup)
        {
            List<string> all = new List<string>();
            for (int i = 0; i < setup.Asteroids.Count; i++) all.AddRange(S.LandmarksOf(setup, i));
            return all;
        }

        /// <summary>A slider released on a value, then Apply.</summary>
        private static void Set(string which, int value)
        {
            Win.Counts.SetPending(which, value);
            Win.Counts.Apply();
        }

        private static void Sliders(Report r)
        {
            if (!r.Require(Win != null && Win.Counts != null && Win.Counts.Slider("asteroids") != null && Win.Counts.Slider("pois") != null, "three sliders")) return;
            ColonySetup own = Win.Setup.Clone();
            int ownAsteroids = own.Asteroids.Count;
            int ownPois = S.MapPoiCount(own);
            List<string> ownLandmarks = AllLandmarks(own).Distinct().ToList();
            int tears = own.Pois.Count(p => p.Type == "TemporalTear");
            r.Info("own: " + ownAsteroids + " asteroids, " + ownPois + " points of interest, landmarks " + string.Join(", ", ownLandmarks.ToArray()));

            // More asteroids, then fewer, then back.
            int steps = Win.History.UndoCount;
            Set("asteroids", ownAsteroids + 6);
            r.Equal(ownAsteroids + 6, Count("asteroids"), "asteroids: six added");
            r.Equal(steps + 1, Win.History.UndoCount, "asteroids: one undo step");
            r.Check(!S.Validate(Win.Setup).Exists(p => p.Code == "HexTaken" || p.Code == "OffMap"), "asteroids: added ones on free hexes");
            Set("asteroids", 3);
            r.Equal(3, Count("asteroids"), "asteroids: down to three");
            r.Check(Win.Setup.StartIndex >= 0 && Win.Setup.Asteroids[Win.Setup.StartIndex].World == own.Asteroids[own.StartIndex].World, "asteroids: the start stays");
            List<string> kept = AllLandmarks(Win.Setup);
            foreach (string id in ownLandmarks)
            {
                if (id == "Teleporter" || id == "TearOpener")
                {
                    r.Check(kept.Contains(id) || Win.Setup.Asteroids.TrueForAll(a => a.IsStart || S.LandmarkUnavailable(Win.Setup, Win.Setup.Asteroids.IndexOf(a), id) != null),
                        "asteroids: " + id + " moved to a remaining asteroid");
                }
            }
            Set("asteroids", 1);
            r.Equal(1, Count("asteroids"), "asteroids: the start alone");
            Win.Undo();
            Win.Undo();
            Win.Undo();
            r.Equal(ownAsteroids, Count("asteroids"), "asteroids: three undos give the own set back");

            // An edited asteroid goes last.
            int edited = Win.Setup.Asteroids.FindIndex(a => !a.IsStart);
            string editedWorld = Win.Setup.Asteroids[edited].World;
            Win.Edit("size", s => s.Asteroids[edited].SizePercent = 90);
            Set("asteroids", 2);
            r.Check(Win.Setup.Asteroids.Exists(a => !a.IsStart && a.World == editedWorld && a.SizePercent == 90), "asteroids: the edited one is kept");
            Win.Undo();
            Win.Undo();

            // Points of interest.
            Set("pois", 5);
            r.Equal(5, Count("pois"), "points of interest: down to five");
            r.Check(tears == 0 || Win.Setup.Pois.Count(p => p.Type == "TemporalTear") >= 1, "points of interest: the Tear stays");
            Set("pois", ownPois + 20);
            r.Equal(ownPois + 20, Count("pois"), "points of interest: back up and twenty more");
            r.Check(Win.Setup.RemovedPois.Count == 0, "points of interest: the seed's removed ones came back first");
            r.Check(!S.Validate(Win.Setup).Exists(p => p.Severity == ProblemSeverity.Error), "points of interest: no error");
            HashSet<HexPos> hexes = new HashSet<HexPos>(Win.Setup.Pois.Select(p => p.Hex));
            r.Equal(Win.Setup.Pois.Count, hexes.Count, "points of interest: distinct hexes");
            Win.Undo();
            Win.Undo();
            r.Equal(ownPois, Count("pois"), "points of interest: undone");

            // The radius goes through the same path.
            Set("radius", own.Radius + 4);
            r.Equal(own.Radius + 4, Win.Setup.Radius, "radius: through the shared slider");
            Win.Undo();

            // Several sliders waiting: nothing changes until Apply, which is one undo step for all of them.
            steps = Win.History.UndoCount;
            Win.Counts.SetPending("radius", own.Radius + 2);
            Win.Counts.SetPending("asteroids", ownAsteroids + 3);
            Win.Counts.SetPending("pois", ownPois + 4);
            r.Equal(own.Radius, Win.Setup.Radius, "waiting: radius unchanged");
            r.Equal(ownAsteroids, Count("asteroids"), "waiting: asteroids unchanged");
            r.Check(Win.Counts.Pending && Win.Counts.ApplyButton != null && !Win.Counts.ApplyButton.Disabled, "waiting: Apply enabled");
            Win.Counts.ApplyButton.Press();
            r.Equal(own.Radius + 2, Win.Setup.Radius, "Apply: radius");
            r.Equal(ownAsteroids + 3, Count("asteroids"), "Apply: asteroids");
            r.Equal(ownPois + 4, Count("pois"), "Apply: points of interest");
            r.Equal(steps + 1, Win.History.UndoCount, "Apply: one undo step for the three");
            r.Check(!Win.Counts.Pending && Win.Counts.ApplyButton.Disabled, "applied: nothing waits, Apply disabled");
            Win.Undo();
            r.Equal(0, S.ChangeCount(Win.Setup), "everything undone: no changes");

            // The radius carries the counts at the number per ring the setup has (as the game's clusters do).
            Win.Counts.SetPending("radius", own.Radius * 2);
            int scaledAsteroids = Math.Min(NcCounts.MostAsteroids, (int)Math.Round((double)ownAsteroids / own.Radius * own.Radius * 2));
            int scaledPois = Math.Min(NcCounts.MostPois, (int)Math.Round((double)ownPois / own.Radius * own.Radius * 2));
            r.Equal(scaledAsteroids, Win.Counts.PendingOf("asteroids"), "radius doubled: asteroids follow per ring");
            r.Equal(scaledPois, Win.Counts.PendingOf("pois"), "radius doubled: points of interest follow per ring");
            Win.Counts.SetPending("asteroids", ownAsteroids + 1);
            Win.Counts.SetPending("radius", own.Radius * 2 + 2);
            r.Equal((int)Math.Round((double)(ownAsteroids + 1) / (own.Radius * 2) * (own.Radius * 2 + 2)), Win.Counts.PendingOf("asteroids"),
                "a tuned count: the radius keeps it per ring");
            Win.Counts.Revert();

            // Caps: 30 asteroids (the option), 200 points of interest, whatever the starmap holds.
            Win.Counts.SetPending("radius", Win.Counts.MaxOf("radius"));
            r.Equal(NcCounts.MostAsteroids, Win.Counts.MaxOf("asteroids"), "asteroid slider stops at the option's cap");
            r.Equal(NcCounts.MostPois, Win.Counts.MaxOf("pois"), "point of interest slider stops at 200");
            r.Check(Win.Counts.PendingOf("asteroids") <= NcCounts.MostAsteroids && Win.Counts.PendingOf("pois") <= NcCounts.MostPois, "the radius stops the counts at their caps",
                Win.Counts.PendingOf("asteroids") + ", " + Win.Counts.PendingOf("pois"));
            Win.Counts.Revert();

            // Default: the cluster's own sizes for this seed.
            r.Check(Win.Counts.DefaultButton.Disabled, "Default disabled at the cluster's own sizes");
            Set("asteroids", ownAsteroids + 2);
            r.Check(!Win.Counts.DefaultButton.Disabled, "Default enabled once changed");
            Win.Counts.DefaultButton.Press();
            r.Equal(ownAsteroids, Win.Counts.PendingOf("asteroids"), "Default: own asteroid count pending");
            r.Equal(own.Radius, Win.Counts.PendingOf("radius"), "Default: own radius pending");
            Win.Counts.Apply();
            r.Equal(ownAsteroids, Count("asteroids"), "Default then Apply: own count");
            Win.Undo();
            Win.Undo();

            // Folding applies what waits: nothing stays pending out of sight.
            steps = Win.History.UndoCount;
            Win.Counts.Expand(true);
            Win.Counts.SetPending("pois", ownPois + 3);
            Win.Counts.Expand(false);
            r.Equal(ownPois + 3, Count("pois"), "folding applies the waiting value");
            r.Equal(steps + 1, Win.History.UndoCount, "folding: one undo step");
            Win.Undo();
            r.Equal(0, S.ChangeCount(Win.Setup), "all undone again");
        }

        private static void SetSeed(int seed) => Win.Edit("seed " + seed, s => S.SetSeed(s, seed), false);

        private static TMP_InputField Field(int index) => Win.Modal.Body.GetComponentsInChildren<TMP_InputField>()[index];

        private static IEnumerator Presets(Report r, string folder)
        {
            if (!r.Require(Win != null, "window open")) yield break;
            r.Equal(folder, ColonyPresets.RootPath, "presets in the test's folder");
            Win.Presets.Open();
            yield return Kit.Frames(2);
            r.Check(Win.Presets.IsOpen && Win.Presets.Listed.Count == 0, "list open, empty");
            Win.Presets.Close();

            // Save the current setup with a changed seed and two more asteroids.
            SetSeed(123456);
            Set("asteroids", Win.Setup.Asteroids.Count + 2);
            string code = S.ToCode(Win.Setup);
            int asteroidCount = Win.Setup.Asteroids.Count;
            Win.Presets.ShowSave();
            yield return Kit.Frames(2);
            r.Check(Win.Modal.IsOpen && Win.Modal.Buttons.ContainsKey("Save"), "save dialog open");
            r.Check(Win.Modal.Buttons["Save"].Disabled, "Save disabled without a name");
            Field(0).text = "My: test?";
            yield return null;
            r.Check(!Win.Modal.Buttons["Save"].Disabled, "Save enabled with a name");
            Win.Modal.Buttons["Save"].Press();
            yield return Kit.Frames(2);
            r.Check(!Win.Modal.IsOpen, "save closes the dialog");
            r.Check(File.Exists(Path.Combine(folder, "My_ test_.txt")), "file written with a safe name", string.Join(", ", Directory.GetFiles(folder)));
            r.Check(Win.BandText != null && Win.BandText.Contains("My_ test_"), "band says it was saved", Win.BandText);

            // Load it after changing the setup: the seed and the asteroids come back.
            SetSeed(42);
            Win.Presets.Open();
            yield return Kit.Frames(2);
            r.Equal(1, Win.Presets.Listed.Count, "one preset listed");
            Win.Presets.Load(Win.Presets.Listed[0]);
            yield return Kit.Frames(2);
            r.Equal(123456, Win.Setup.Seed, "load keeps the preset's seed");
            r.Equal(asteroidCount, Win.Setup.Asteroids.Count, "load brings its asteroids");
            r.Equal(code, S.ToCode(Win.Setup), "loaded setup equals the saved one");
            r.Check(!Win.Presets.IsOpen, "list closed after a load");

            // Saving the same name says it replaces.
            Win.Presets.ShowSave();
            Field(0).text = "My_ test_";
            yield return null;
            LocText hint = Win.Modal.Body.GetComponentsInChildren<LocText>().FirstOrDefault(t => t.name == "Hint");
            r.Check(hint != null && hint.text.Length > 0, "an existing name says it replaces", hint?.text);
            Win.Modal.Close();

            // Rename, delete, undo the delete.
            ColonyPreset preset = ColonyPresets.List()[0];
            Win.Presets.ShowRename(preset);
            Field(0).text = "Renamed";
            yield return null;
            Win.Modal.Buttons["Rename"].Press();
            yield return null;
            r.Check(File.Exists(Path.Combine(folder, "Renamed.txt")) && !File.Exists(preset.Path), "renamed on disk");
            preset = ColonyPresets.List()[0];
            Win.Presets.Delete(preset);
            yield return null;
            r.Check(!File.Exists(preset.Path), "deleted on disk");
            r.Check(Win.BandText != null && Win.BandText.Contains("Renamed"), "band says it was deleted", Win.BandText);
            UiButton undo = Win.GetComponentsInChildren<UiButton>().FirstOrDefault(b => b.name == "Action" && b.gameObject.activeInHierarchy);
            r.Check(undo != null, "band offers Undo");
            undo?.Press();
            yield return null;
            r.Check(File.Exists(preset.Path), "Undo brings the file back");

            // Import a code: saved under its name and loaded.
            SetSeed(777);
            Win.Presets.ShowImport(code);
            yield return Kit.Frames(2);
            Field(1).text = "Shared";
            yield return null;
            LocText summary = Win.Modal.Body.GetComponentsInChildren<LocText>().FirstOrDefault(t => t.name == "Summary");
            r.Check(summary != null && summary.text.Contains(asteroidCount.ToString()), "import shows what the code holds", summary?.text);
            r.Check(!Win.Modal.Buttons["Import"].Disabled, "Import enabled");
            Win.Modal.Buttons["Import"].Press();
            yield return Kit.Frames(2);
            r.Check(File.Exists(Path.Combine(folder, "Shared.txt")), "import saves a preset");
            r.Equal(123456, Win.Setup.Seed, "import loads it");
            Win.Presets.ShowImport("not a code");
            yield return null;
            r.Check(Win.Modal.Buttons["Import"].Disabled, "Import disabled for text that is not a code");
            Win.Modal.Close();
            Win.ResetAll();
        }

        private static IEnumerator Shot(Report r, string name)
        {
            yield return Kit.Frames(4);
            string dir = Path.Combine(Kit.StateDir, "ncshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
            if (File.Exists(path)) File.Delete(path);
            Type type = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            MethodInfo capture = type?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
            if (!r.Check(capture != null, "ScreenCapture.CaptureScreenshot found")) yield break;
            capture.Invoke(null, new object[] { path });
            bool[] done = { false };
            yield return Kit.Until(() => File.Exists(path) && new FileInfo(path).Length > 0, 10f, done);
            yield return Kit.Frames(2);
            r.Check(done[0], "screenshot " + name, path);
        }

        private static IEnumerator Shots(Report r)
        {
            ColonyPresets.Save("Chaos 20 rings", S.ToCode(Win.Setup));
            ColonyPresets.Save("Ceres start, slow Demolior", S.ToCode(Win.Setup));
            yield return Shot(r, "sp-main");
            // The pointer stays over the chip (as a player's would) while the open panel is shot.
            PointerEventData hover = new PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            ExecuteEvents.Execute(Win.Counts.gameObject, hover, ExecuteEvents.pointerEnterHandler);
            Win.Counts.SetPending("radius", Win.Setup.Radius + 4);
            yield return Shot(r, "sp-counts-open");
            Win.Counts.Revert();
            ExecuteEvents.Execute(Win.Counts.gameObject, hover, ExecuteEvents.pointerExitHandler);
            Win.Counts.Expand(false);
            Win.List.ShowTab(true);
            yield return Shot(r, "sp-poi-tab");
            Win.List.ShowTab(false);
            Win.MoreButton.Press();
            yield return Shot(r, "sp-more");
            Win.Menu.Close();
            Win.Panels.OpenStyle();
            yield return Shot(r, "sp-style");
            Win.Panels.Cancel();
            Win.Presets.Open();
            yield return Shot(r, "sp-presets");
            Win.Presets.Close();
            Win.Presets.ShowSave();
            Field(0).text = "Chaos 20 rings";
            yield return Shot(r, "sp-save");
            Win.Modal.Close();
            Win.Presets.ShowImport(S.ToCode(Win.Setup));
            yield return Shot(r, "sp-import");
            Win.Modal.Close();
        }
    }
}
