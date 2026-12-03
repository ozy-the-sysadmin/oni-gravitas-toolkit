// New colony window (stage B). Front end only (the main menu): opens the window and drives every control through the
// window's own methods (the same code paths as the clicks), asserting the setup after each; screenshots of every view
// are written in-process to <Kit.StateDir>\ncshots\<name>.png (ScreenCapture.CaptureScreenshot, by reflection).
// arg: ';'-separated steps (default "all"):
//   open        opens the window on a fresh setup (as New Game does)
//   toolbar     undo/redo, Reroll, the starting asteroid button, count sliders waiting for Apply and Esc, More menu
//   map         drag an asteroid and a point of interest, refused drop, "Add here" (Temporal Tear), object menu (unpin, remove)
//   list        row reroll, row remove (landmark message), + Add flow, Add random, lazy rows
//   card        asteroid card and every picker: asteroid (random, whole cluster), size, traits, showers, light, geysers, landmarks
//   panels      story traits (tick, shuffle, Demolior time), points of interest (list tab, add, reroll, remove, chooser, card), game settings, content
//   footer      asteroid size window, changes count and Reset, validation errors disable Start and show in the band
//   shots       screenshots of each view
//   close       Cancel closes the window
//   all         every step above in order
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Klei.CustomSettings;
using OniKit.Ui;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using UnityEngine;

namespace OniTests
{
    public static class NewColonyUiTest
    {
        private static NcWindow Win => NcWindow.Current;

        private static IColonySetupService S => NewColonyFeature.Service;

        private static ColonySetup Setup => Win.Setup;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("NewColonyUi " + arg, output);
            if (string.IsNullOrEmpty(arg) || arg == "all")
            {
                arg = "open;shots;toolbar;map;list;card;panels;footer;close";
            }
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0)
                {
                    continue;
                }
                r.Info("> " + step);
                IEnumerator body = null;
                try
                {
                    switch (step)
                    {
                        case "open": body = Open(r); break;
                        case "toolbar": body = Toolbar(r); break;
                        case "map": body = Map(r); break;
                        case "list": body = List(r); break;
                        case "card": body = Card(r); break;
                        case "panels": body = Panels(r); break;
                        case "footer": body = Footer(r); break;
                        case "shots": body = Shots(r); break;
                        case "close": body = Close(r); break;
                        default: r.Check(false, "unknown step " + step); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                if (body != null)
                {
                    yield return Guard(body, r, step);
                }
            }
            r.Summary();
        }

        /// <summary>Runs a step's coroutine, turning an exception into a failure instead of stopping the test.</summary>
        private static IEnumerator Guard(IEnumerator body, Report r, string step)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext())
                    {
                        yield break;
                    }
                    current = body.Current;
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                    yield break;
                }
                yield return current;
            }
        }

        // ------------------------------------------------------------------------------------------------

        private static IEnumerator Shot(Report r, string name)
        {
            yield return Kit.Frames(4);
            string dir = Path.Combine(Kit.StateDir, "ncshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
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

        private static bool NoModal(Report r, string what)
        {
            return r.Check(!Win.Modal.IsOpen, what + ": no modal left open");
        }

        private static int NonStart() => Setup.Asteroids.FindIndex(a => !a.IsStart);

        /// <summary>Clicks a More menu item by its label.</summary>
        private static void MenuItem(string label)
        {
            Win.MoreButton.Press();
            Win.Menu.Close();
            Win.MoreItems().First(i => i.Label == label).OnClick();
        }

        // ------------------------------------------------------------------------------------------------

        private static IEnumerator Open(Report r)
        {
            if (!r.Require(MainMenu.Instance != null, "in the main menu"))
            {
                yield break;
            }
            if (!r.Require(S != null, "New colony option on (service available)"))
            {
                yield break;
            }
            r.Check(NewColonyFeature.Window is NewColonyWindow, "window registered");
            Win?.Close();
            yield return Kit.Frames(2);
            NewColonyFeature.Window.Open(S, S.CreateFromCurrentSettings());
            yield return Kit.Frames(5);
            if (!r.Require(Win != null, "window open"))
            {
                yield break;
            }
            r.Check(Win.IsActive(), "screen active");
            r.Check(!Win.History.CanUndo && Win.UndoButton.Disabled, "undo disabled at start");
            r.Check(Win.RedoButton.Disabled, "redo disabled at start");
            r.Equal(0, S.ChangeCount(Setup), "no changes at start");
            r.Check(!Win.ResetButton.gameObject.activeSelf, "Reset hidden with no change");
            r.Check(!Win.StartButton.Disabled, "Start enabled (no error)");
            r.Check(Win.StartAsteroidButton != null && Win.StartAsteroidButton.Label.text == Win.AsteroidName(Setup, Setup.StartIndex), "toolbar names the starting asteroid",
                Win.StartAsteroidButton?.Label?.text);
            r.Check(Win.StoriesButton != null && Win.ContentButton != null && Win.RerollButton != null, "toolbar: story traits, content, Reroll");
            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                r.Equal(ColonyStarmap.HexCount(Setup.Radius), Win.Map.VisibleHexes, "one pooled hex per starmap hex");
                r.Check(Win.Map.Item(false, Setup.StartIndex) != null, "start asteroid on the map");
            }
            r.Check(Win.List.BoundRows > 0 && Win.List.BoundRows <= Setup.Asteroids.Count, "rows bound only for asteroids", "bound " + Win.List.BoundRows);
        }

        private static IEnumerator Toolbar(Report r)
        {
            int seed = Setup.Seed;
            int asteroids = Setup.Asteroids.Count;
            int pois = S.MapPoiCount(Setup);
            int radius0 = Setup.Radius;
            string startWorld = Setup.Asteroids[Setup.StartIndex].World;
            List<string> worlds = Setup.Asteroids.Select(a => a.World).ToList();
            List<string> poiTypes = Setup.Pois.Select(p => p.Type + p.Hex).ToList();
            Win.RerollButton.Press();
            yield return null;
            bool fixedSeed = S.Cluster(Setup.ClusterId)?.FixedSeed != -1;
            r.Check(fixedSeed || Setup.Seed != seed, "Reroll: new seed");
            r.Equal(startWorld, Setup.Asteroids[Setup.StartIndex].World, "Reroll keeps the starting asteroid");
            r.Equal(radius0, Setup.Radius, "Reroll keeps the radius");
            r.Equal(asteroids, Setup.Asteroids.Count, "Reroll keeps the asteroid count");
            r.Equal(pois, S.MapPoiCount(Setup), "Reroll keeps the point of interest count");
            if (DlcManager.FeatureClusterSpaceEnabled() && !fixedSeed)
            {
                r.Check(!worlds.SequenceEqual(Setup.Asteroids.Select(a => a.World)), "Reroll draws other asteroids");
                r.Check(!poiTypes.SequenceEqual(Setup.Pois.Select(p => p.Type + p.Hex)), "Reroll draws other points of interest");
            }
            r.Check(Win.History.CanUndo && !Win.UndoButton.Disabled, "Reroll is an undo step");
            Win.Undo();
            r.Equal(seed, Setup.Seed, "undo restores the seed");
            r.Check(worlds.SequenceEqual(Setup.Asteroids.Select(a => a.World)), "undo restores the asteroids");
            r.Check(Win.History.CanRedo, "redo available");
            Win.Redo();
            r.Check(fixedSeed || Setup.Seed != seed, "redo re-applies the reroll");
            Win.Undo();

            // The starting asteroid's choice from the toolbar: a pick applies at once.
            Win.StartAsteroidButton.Press();
            yield return null;
            r.Equal("pick", Win.Cards.View, "the start button opens the starting asteroid choice");
            yield return Shot(r, "picker-start-toolbar");
            ClusterInfo another = S.Clusters().FirstOrDefault(c => c.Id != Setup.ClusterId && c.Category == S.Cluster(Setup.ClusterId).Category);
            if (another != null)
            {
                Win.Cards.PickCluster(another.Id);
                r.Check(!Win.Modal.IsOpen, "a pick closes the choice");
                r.Equal(another.Id, Setup.ClusterId, "the pick sets that cluster's start");
                r.Equal(S.Cluster(another.Id).StartWorld, Setup.Asteroids[Setup.StartIndex].World, "its starting asteroid");
                r.Equal(Win.AsteroidName(Setup, Setup.StartIndex), Win.StartAsteroidButton.Label.text, "the toolbar names the new start");
                Win.Undo();
            }
            else
            {
                Win.Cards.Cancel();
            }
            NoModal(r, "start choice");

            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                int radius = Setup.Radius;
                int steps = Win.History.UndoCount;
                UiSlider slider = Win.Counts.Slider("radius");
                Win.Counts.Expand(true);
                slider.Drag(Math.Min(slider.Steps - 1, slider.Value + 2));
                r.Equal(radius, Setup.Radius, "radius slider: nothing changes before Apply");
                r.Check(Win.Counts.Pending, "radius slider: a value waits for Apply");
                Win.Escape();
                r.Check(!Win.Counts.Pending && Win.Counts.PendingOf("radius") == radius, "Esc drops the waiting value");
                r.Check(NcWindow.Current == Win, "that Esc leaves the window open");
                slider.Drag(Math.Min(slider.Steps - 1, slider.Value + 2));
                Win.Counts.ApplyButton.Press();
                r.Check(Setup.Radius > radius, "Apply: larger radius", radius + " -> " + Setup.Radius);
                r.Equal(steps + 1, Win.History.UndoCount, "Apply is one undo step");
                r.Equal(ColonyStarmap.HexCount(Setup.Radius), Win.Map.VisibleHexes, "map redrawn at the new radius");
                Win.Undo();
                r.Equal(radius, Setup.Radius, "undo restores the radius");
            }

            Win.MoreButton.Press();
            yield return null;
            int menuItems = DlcManager.FeatureClusterSpaceEnabled() ? 4 : 3;
            r.Check(Win.Menu.IsOpen && Win.Menu.Items.Count == menuItems, "More menu: asteroid size and settings, a line, the game's screens", Win.Menu.Items.Count.ToString());
            yield return Shot(r, "menu-more");
            Win.Menu.Close();
            Win.ResetAll();
            r.Equal(0, S.ChangeCount(Setup), "reset: no changes");
        }

        private static IEnumerator Map(Report r)
        {
            if (!DlcManager.FeatureClusterSpaceEnabled())
            {
                r.Info("base game: no starmap");
                yield break;
            }
            int i = NonStart();
            if (!r.Require(i >= 0, "an outer asteroid"))
            {
                yield break;
            }
            HexPos? free = S.NearestFreeHex(Setup, new HexPos(1, 1));
            if (r.Require(free.HasValue, "a free hex"))
            {
                bool moved = Win.Map.TestDrag(false, i, free.Value);
                r.Check(moved && Setup.Asteroids[i].Hex == free.Value && Setup.Asteroids[i].Pinned, "drag an asteroid onto a free hex pins it there");
                int steps = Win.History.UndoCount;
                HexPos taken = Setup.Asteroids[Setup.StartIndex].Hex;
                r.Check(!Win.Map.TestDrag(false, i, taken), "drop on a taken hex refused");
                r.Equal(steps, Win.History.UndoCount, "refused drop: no step");
                Win.ObjectMenu(false, i, new Vector2(Screen.width / 2f, Screen.height / 2f));
                r.Check(Win.Menu.Choose(NcText.Unpin), "object menu: unpin");
                r.Check(!Setup.Asteroids[i].Pinned, "unpinned");
                Win.Undo();
                Win.Undo();
            }
            if (Setup.Pois.Count > 0)
            {
                HexPos? poiHex = S.NearestFreeHex(Setup, new HexPos(-2, 1));
                if (poiHex.HasValue)
                {
                    r.Check(Win.Map.TestDrag(true, 0, poiHex.Value), "drag a point of interest");
                    Win.Undo();
                }
            }
            HexPos? empty = S.NearestFreeHex(Setup, new HexPos(0, 2));
            if (r.Require(empty.HasValue, "an empty hex"))
            {
                int tears = Setup.Pois.Count(p => p.Type == ColonyCatalog.TearPrefab);
                Win.EmptyHexMenu(empty.Value, new Vector2(Screen.width / 2f, Screen.height / 2f));
                yield return null;
                r.Check(Win.Menu.IsOpen, "Add here menu open");
                yield return Shot(r, "menu-addhere");
                r.Check(Win.Menu.Choose(NcText.AddTear), "Add here: Temporal Tear");
                r.Equal(tears + 1, Setup.Pois.Count(p => p.Type == ColonyCatalog.TearPrefab), "a Tear was added");
                r.Check(Setup.Pois.Exists(p => p.Type == ColonyCatalog.TearPrefab && p.Hex == empty.Value), "on that hex");
                Win.Undo();
            }
            if (Setup.Pois.Count > 0)
            {
                int pois = Setup.Pois.Count;
                Win.ObjectMenu(true, 0, new Vector2(Screen.width / 2f, Screen.height / 2f));
                r.Check(Win.Menu.Choose(NcText.Remove), "object menu: remove a point of interest");
                r.Equal(pois - 1, Setup.Pois.Count, "point of interest removed");
                Win.Undo();
            }
        }

        private static IEnumerator List(Report r)
        {
            int count = Setup.Asteroids.Count;
            int last = Setup.Asteroids.Count - 1;
            NcRow row = Win.List.RowOf(last);
            if (r.Require(row != null, "row of the last asteroid bound"))
            {
                string world = Setup.Asteroids[last].World;
                row.RerollButton.Press();
                r.Check(Setup.Asteroids[last].World != world, "row reroll: another asteroid");
                Win.Undo();
                row = Win.List.RowOf(last);
                if (!Setup.Asteroids[last].IsStart)
                {
                    row.RemoveButton.Press();
                    r.Equal(count - 1, Setup.Asteroids.Count, "row remove");
                    r.Check(!Win.Modal.IsOpen, "remove opens no card");
                    Win.Undo();
                    r.Equal(count, Setup.Asteroids.Count, "undo puts it back");
                }
            }
            NcRow start = Win.List.RowOf(Setup.StartIndex);
            r.Check(start != null && !start.RemoveButton.gameObject.activeSelf, "the start row has no remove icon");
            // An asteroid that carries a landmark: removing it says where the landmark went.
            int carrier = -1;
            for (int i = 0; i < Setup.Asteroids.Count && carrier < 0; i++)
            {
                if (!Setup.Asteroids[i].IsStart && S.LandmarksOf(Setup, i).Count > 0)
                {
                    carrier = i;
                }
            }
            if (carrier >= 0)
            {
                Win.RemoveAsteroid(carrier);
                r.Check(Win.BandText != null, "landmark carrier removed: band message", Win.BandText);
                yield return Shot(r, "band-message");
                Win.Undo();
                r.Check(Win.BandText == null || !Win.BandText.Contains(NcText.Remove), "undo clears the message");
            }
            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                Win.AddRandom();
                r.Equal(count + 1, Setup.Asteroids.Count, "Add random");
                Win.Undo();
                Win.AddButton.Press();
                yield return null;
                r.Check(Win.Modal.IsOpen && Win.Cards.Adding && Win.Cards.View == "pick", "+ Add opens the picker");
                yield return Shot(r, "add-picker");
                WorldChoice choice = Win.Cards.Choices.FirstOrDefault(c => c.Unavailable == null);
                if (r.Require(choice != null, "an addable asteroid"))
                {
                    Win.Cards.PickWorld(choice.World.Path);
                    r.Equal("card", Win.Cards.View, "picking shows the new asteroid's card");
                    r.Check(Win.Modal.Buttons.ContainsKey(NcText.AddButton), "card has Add");
                    yield return Shot(r, "add-card");
                    Win.Modal.Buttons[NcText.AddButton].Press();
                    r.Equal(count + 1, Setup.Asteroids.Count, "Add adds it");
                    r.Equal(choice.World.Path, Setup.Asteroids[Setup.Asteroids.Count - 1].World, "the chosen asteroid");
                    Win.Undo();
                }
                NoModal(r, "add");
            }
        }

        private static IEnumerator Card(Report r)
        {
            int start = Setup.StartIndex;
            Win.OpenAsteroid(start);
            yield return null;
            r.Check(Win.Modal.IsOpen && Win.Cards.View == "card", "card open");
            r.Check(Win.Modal.Buttons[NcText.ResetAsteroid].Disabled, "Reset this asteroid disabled when nothing differs");
            yield return Shot(r, "card-start");

            // Traits.
            Win.Cards.OpenPicker("traits");
            yield return Shot(r, "picker-traits");
            Win.Cards.SetTraitMode(2);
            r.Check(Win.Cards.Draft.Asteroids[start].TraitsChosen && Win.Cards.Draft.Asteroids[start].Traits.Count == 0, "No traits");
            Win.Cards.Back();
            r.Check(!Win.Cards.Draft.Asteroids[start].TraitsChosen, "Back discards the picker's change");
            Win.Cards.OpenPicker("traits");
            List<TraitInfo> traits = S.Traits(Win.Cards.Draft, start);
            if (traits.Count > 0)
            {
                Win.Cards.ToggleTrait(traits[0].Id);
                r.Check(Win.Cards.Draft.Asteroids[start].TraitsChosen, "ticking a trait chooses");
            }
            Win.Cards.RollTraits();
            r.Check(Win.Cards.Draft.Asteroids[start].TraitsChosen, "roll other traits");
            Win.Cards.Done();

            // Showers.
            Win.Cards.OpenPicker("showers");
            yield return Shot(r, "picker-showers");
            SeasonInfo season = S.Seasons(Win.Cards.Draft, start).FirstOrDefault(s => s.Unavailable == null);
            if (season != null)
            {
                Win.Cards.ToggleSeason(season.Id);
                r.Check(Win.Cards.Draft.Asteroids[start].Seasons != null, "a shower choice");
            }
            Win.Cards.Done();

            // Light.
            Win.Cards.OpenPicker("light");
            yield return Shot(r, "picker-light");
            UiSlider sun = Win.Cards.LightSlider(ColonyCatalog.SunlightCategory);
            if (r.Require(sun != null, "sunlight slider"))
            {
                sun.Drag(sun.Value == 0 ? 1 : 0);
                r.Check(Win.Cards.Draft.Asteroids[start].Sunlight != null, "sunlight chosen");
            }
            Win.Cards.LightSwitch?.Toggle();
            r.Check(Win.Cards.Draft.Asteroids[start].NorthernLights != null, "northern lights switched");
            Win.Cards.Done();

            // Size.
            Win.Cards.OpenPicker("size");
            yield return Shot(r, "picker-size");
            Win.Cards.SizeSlider.Drag(4);
            r.Equal(70, Win.Cards.Draft.Asteroids[start].SizePercent, "size 70 %");
            Win.Cards.Done();

            // Geysers.
            Win.Cards.OpenPicker("geysers");
            yield return Shot(r, "picker-geysers");
            Win.Cards.Go("geyadd");
            yield return Shot(r, "picker-geyser-add");
            GeyserTypeInfo geyser = S.GeyserTypes(Win.Cards.Draft).FirstOrDefault(g => g.Unavailable == null);
            if (geyser != null)
            {
                Win.Cards.AddGeyser(geyser.Id);
                r.Equal(1, Win.Cards.Draft.Asteroids[start].Geysers.Added[geyser.Id], "geyser added");
                r.Equal("geysers", Win.Cards.View, "a pick returns to the geyser list");
                Win.Cards.SetGeyserCount(geyser.Id, true, 0, 3);
                r.Equal(3, Win.Cards.Draft.Asteroids[start].Geysers.Added[geyser.Id], "stepper sets the count");
            }
            Win.Cards.Done();

            // Landmarks (Spaced Out).
            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                Win.Cards.OpenPicker("lm");
                yield return Shot(r, "picker-landmarks");
                Win.Cards.Go("lmadd");
                yield return Shot(r, "picker-landmark-add");
                Win.Cards.Back();
                Win.Cards.Done();
            }

            r.Check(!Win.Modal.Buttons[NcText.ResetAsteroid].Disabled, "Reset this asteroid enabled after edits");
            yield return Shot(r, "card-edited");
            int steps = Win.History.UndoCount;
            Win.Modal.Buttons[NcText.Ok].Press();
            r.Equal(steps + 1, Win.History.UndoCount, "card OK is one undo step");
            AsteroidSetup a = Setup.Asteroids[start];
            r.Check(a.TraitsChosen && a.SizePercent == 70 && a.Sunlight != null, "card applied to the setup");
            NoModal(r, "card OK");
            Win.Undo();
            r.Check(!Setup.Asteroids[start].TraitsChosen && Setup.Asteroids[start].SizePercent == 100, "undo reverts the whole card");

            // Cancel discards.
            Win.OpenAsteroid(start);
            Win.Cards.OpenPicker("size");
            Win.Cards.SizeSlider.Drag(0);
            Win.Cards.Done();
            Win.Modal.Buttons[NcText.Cancel].Press();
            r.Equal(100, Setup.Asteroids[start].SizePercent, "card Cancel discards");

            // Asteroid picker: whole cluster and random.
            Win.OpenAsteroid(start);
            Win.Cards.OpenPicker("pick");
            yield return Shot(r, "picker-start");
            ClusterInfo other = S.Clusters().FirstOrDefault(c => c.Id != Setup.ClusterId && c.Category == S.Cluster(Setup.ClusterId).Category);
            if (other != null)
            {
                Win.Cards.PickCluster(other.Id);
                r.Equal(other.Id, Win.Cards.Draft.ClusterId, "whole cluster picked (draft)");
                Win.Modal.Buttons[NcText.Ok].Press();
                r.Equal(other.Id, Setup.ClusterId, "cluster changed by OK");
                Win.Undo();
            }
            else
            {
                Win.Cards.Cancel();
            }
            int outer = NonStart();
            if (outer >= 0)
            {
                string world = Setup.Asteroids[outer].World;
                Win.OpenAsteroid(outer);
                Win.Cards.OpenPicker("pick");
                yield return Shot(r, "picker-swap");
                Win.Cards.SetSearch("zzzz-no-match");
                r.Equal(0, Win.Cards.Choices.Count, "search filters the tiles");
                Win.Cards.SetSearch("");
                Win.Cards.PickRandom();
                r.Check(Win.Cards.Draft.Asteroids[outer].World != world, "Random swaps the asteroid (draft)");
                Win.Modal.Buttons[NcText.Ok].Press();
                r.Check(Setup.Asteroids[outer].World != world, "swap applied");
                Win.Undo();
            }
            // Esc with no modal open closes the window itself.
            if (Win.Modal.IsOpen)
            {
                Win.Escape();
            }
            NoModal(r, "card");
        }

        private static IEnumerator Panels(Report r)
        {
            // Story traits.
            r.Check(!Win.MoreItems().Any(i => i.Label == NcText.StoryTraits || i.Label == NcText.Content), "story traits and content left the ⋯ menu");
            Win.StoriesButton.Press();
            yield return null;
            r.Equal("stories", Win.Panels.View, "story traits modal");
            yield return Shot(r, "stories");
            StoryInfo story = S.Stories(Setup).FirstOrDefault(s => !s.SetPiece && s.Unavailable == null);
            if (story != null)
            {
                bool had = Setup.Stories.Contains(story.Id);
                Win.Panels.ToggleStory(story.Id);
                Win.Modal.Buttons[NcText.Ok].Press();
                r.Equal(!had, Setup.Stories.Contains(story.Id), "story toggled by OK");
                Win.Undo();
            }
            Win.Panels.OpenStories();
            Win.Panels.ShuffleStories();
            r.Check(Win.Panels.Draft.Stories.Count >= 1, "shuffle picks stories");
            StoryInfo demolior = S.Stories(Win.Panels.Draft).FirstOrDefault(s => s.SetPiece && s.Id.Contains("Demolior") && s.Unavailable == null);
            if (demolior != null)
            {
                if (!Win.Panels.Draft.Stories.Contains(demolior.Id) && !demolior.ClusterBrings)
                {
                    Win.Panels.ToggleStory(demolior.Id);
                }
                Win.Panels.SelectStory(demolior.Id);
                r.Check(Win.Panels.DemoliorSlider != null, "Demolior time slider shown");
                yield return Shot(r, "stories-demolior");
                Win.Panels.DemoliorSlider?.Drag(Win.Panels.DemoliorSlider.Value + 3);
                r.Check(S.DemoliorCycles(Win.Panels.Draft) != 200, "Demolior time changed (draft)", S.DemoliorCycles(Win.Panels.Draft).ToString());
            }
            Win.Panels.Cancel();
            NoModal(r, "stories");

            // Points of interest.
            if (DlcManager.FeatureClusterSpaceEnabled() && Setup.Pois.Count > 0)
            {
                // The list's second tab: one row per point of interest, nearby and distant.
                Win.List.Tab(1).Button.Press();
                yield return null;
                r.Check(Win.List.ShowsPois, "points of interest tab");
                r.Equal(S.MapPoiCount(Setup).ToString(), Win.List.Tab(1).Count, "the tab counts them as the slider does");
                yield return Shot(r, "pois");
                NcPoiRow row = Win.List.PoiRowOf(0);
                if (r.Require(row != null, "a point of interest row"))
                {
                    r.Equal(Win.PoiName(Setup.Pois[0].Type), row.NameText, "row names it");
                    r.Check(!string.IsNullOrEmpty(row.GivesText), "row says what it gives", row.GivesText);
                }
                int pois = Setup.Pois.Count;
                Win.AddRandom();
                r.Equal(pois + 1, Setup.Pois.Count, "Add random on this tab adds a point of interest");
                Win.Undo();
                Win.Add();
                r.Equal("poiadd", Win.Panels.View, "+ Add on this tab opens the point of interest chooser");
                Win.Panels.ChoosePoi(S.PoiTypes(Setup).First(t => t.IsHarvestable).Id);
                r.Equal(pois + 1, Setup.Pois.Count, "a chosen point of interest is added");
                Win.Undo();
                int field = Setup.Pois.FindIndex(p => S.PoiType(p.Type)?.IsHarvestable == true);
                if (field >= 0)
                {
                    string before = Setup.Pois[field].Type;
                    Win.RerollPoi(field);
                    r.Check(Setup.Pois[field].Type != before, "reroll gives another type", before + " -> " + Setup.Pois[field].Type);
                    Win.Undo();
                    Win.RemovePoi(field);
                    r.Equal(pois - 1, Setup.Pois.Count, "remove takes it off");
                    Win.Undo();
                }
                Win.OpenAsteroid(Setup.StartIndex);
                r.Check(!Win.List.ShowsPois, "opening an asteroid shows the asteroids tab");
                Win.Cards.Cancel();

                int harvest = Setup.Pois.FindIndex(p => S.PoiType(p.Type)?.IsHarvestable == true);
                if (harvest >= 0)
                {
                    Win.OpenPoi(harvest);
                    yield return Shot(r, "poi-card");
                    if (r.Require(Win.Panels.CapacitySlider != null, "capacity slider"))
                    {
                        Win.Panels.CapacitySlider.Drag(Win.Panels.CapacitySlider.Steps - 1);
                        Win.Panels.RefillSlider.Drag(0);
                        Win.Modal.Buttons[NcText.Ok].Press();
                        r.Check(Setup.Pois.Exists(p => p.CapacityKg != null), "capacity applied");
                        Win.Undo();
                    }
                }
            }

            // Game settings.
            MenuItem(NcText.Settings);
            yield return null;
            r.Equal("settings", Win.Panels.View, "game settings modal");
            yield return Shot(r, "settings");
            if (Win.Panels.SettingSliders.TryGetValue("CalorieBurn", out UiSlider hunger))
            {
                hunger.Drag(0);
                Win.Modal.Buttons[NcText.Ok].Press();
                r.Equal("Custom", S.Preset(Setup), "a changed setting makes the preset Custom");
                Win.Undo();
                r.Equal("Survival", S.Preset(Setup), "undo restores Survival");
            }
            else
            {
                Win.Panels.Cancel();
            }
            Win.Panels.OpenGameSettings();
            Win.Panels.ApplyPreset(1);
            Win.Modal.Buttons[NcText.Ok].Press();
            r.Equal("NoSweat", S.Preset(Setup), "No Sweat preset");
            Win.Undo();

            // Content and mixing.
            Win.ContentButton.Press();
            yield return null;
            r.Equal("content", Win.Panels.View, "content modal");
            yield return Shot(r, "content");
            KeyValuePair<string, UiSwitch> pack = Win.Panels.PackSwitches.FirstOrDefault(p => !p.Value.Disabled && p.Value.On);
            if (pack.Value != null)
            {
                pack.Value.Toggle();
                Win.Panels.ApplyContent();
                Setup.Mixing.TryGetValue(pack.Key, out string level);
                r.Equal(ColonyCatalog.Disabled, level, "pack turned off");
                Win.Undo();
            }
            else
            {
                Win.Panels.Cancel();
            }
            NoModal(r, "panels");
        }

        private static IEnumerator Footer(Report r)
        {
            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                string cluster = Setup.ClusterId;
                int category = S.Cluster(cluster).Category;
                MenuItem(NcText.AsteroidSize);
                r.Equal("style", Win.Panels.View, "asteroid size window");
                yield return Shot(r, "style");
                Win.Panels.ChooseStyle(category == 2 ? 1 : 2);
                r.Check(!Win.Modal.IsOpen, "choosing closes it");
                r.Check(S.Cluster(Setup.ClusterId).Category != category, "the other asteroid size loads its cluster");
                Win.Undo();
                r.Equal(cluster, Setup.ClusterId, "undo restores the cluster");
            }
            if (NonStart() >= 0)
            {
                Win.RemoveAsteroid(NonStart());
            }
            r.Check(S.ChangeCount(Setup) > 0 || !DlcManager.FeatureClusterSpaceEnabled(), "a change is counted");
            r.Check(Win.ResetButton.gameObject.activeSelf || !DlcManager.FeatureClusterSpaceEnabled(), "Reset shown with changes");
            yield return Shot(r, "changes");
            Win.ResetButton.Press();
            r.Equal(0, S.ChangeCount(Setup), "Reset returns everything");
            Win.Undo();
            Win.ResetAll();

            // A technical error (two asteroids on one hex) disables Start and shows in the band.
            int i = Setup.StartIndex;
            int j = NonStart();
            if (j >= 0)
            {
                Win.Edit("test error", s =>
                {
                    s.Asteroids[j].Hex = s.Asteroids[i].Hex;
                    s.Asteroids[j].Pinned = true;
                }, false);
                r.Check(S.Validate(Setup).Exists(p => p.Severity == ProblemSeverity.Error), "the setup has an error");
                r.Check(Win.StartButton.Disabled, "Start disabled on an error");
                r.Check(Win.BandText != null, "error in the band", Win.BandText);
                yield return Shot(r, "band-error");
                Win.StartColony();
                r.Check(NcWindow.Current != null, "Start does nothing while there is an error");
                Win.Undo();
                r.Check(!Win.StartButton.Disabled, "Start enabled again");
            }

            // Help popover.
            Win.Panels.OpenGameSettings();
            yield return null;
            UiInline help = Win.Modal.Body.GetComponentsInChildren<UiInline>().FirstOrDefault(x => x.name == "Help");
            if (help != null)
            {
                help.Press();
                r.Check(Win.Popover.IsOpen, "\"?\" opens a popover");
                yield return Shot(r, "help-popover");
                Win.Escape();
                r.Check(!Win.Popover.IsOpen && Win.Modal.IsOpen, "Esc closes the popover only");
            }
            Win.Escape();
            NoModal(r, "Esc closes the modal");
        }

        private static IEnumerator Shots(Report r)
        {
            yield return Shot(r, "main");
        }

        private static IEnumerator Close(Report r)
        {
            UiButton cancel = null;
            foreach (UiButton b in Win.GetComponentsInChildren<UiButton>())
            {
                if (b.name == "Cancel")
                {
                    cancel = b;
                }
            }
            if (cancel != null)
            {
                cancel.Press();
            }
            else
            {
                Win.Close();
            }
            yield return Kit.Frames(3);
            r.Check(NcWindow.Current == null, "Cancel closes the window");
            r.Check(MainMenu.Instance != null, "main menu still there");
        }
    }
}
