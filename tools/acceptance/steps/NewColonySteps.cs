// New colony (option ClusterSetup): the main menu's New Game window, driven as a player drives it.
// These scenarios leave the colony the run loaded (main menu, a new colony): the runner loads the launch's save again
// after their cleanups. The cleanups here delete a started colony's saves and put back the main menu's chosen cluster.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using OniTests.Acceptance;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UiButton = OniKit.Ui.UiButton;
using UiSwitch = OniKit.Ui.UiSwitch;
using UiText = OniKit.Ui.UiText;

namespace OniTests
{
    public static class NewColonySteps
    {
        private const string NewSaveKey = "new colony: new colony save";
        private const string FirstKey = "new colony: setup at first";
        private const string BeforeRerollKey = "new colony: setup before the reroll";
        private const string StartedKey = "new colony: setup started";
        private const string TearType = "TemporalTear";

        // ------------------------------------------------------------------------------------------------
        // Leaving and coming back
        // ------------------------------------------------------------------------------------------------

        [Given("the player is at the main menu")]
        public static IEnumerator AtMainMenu()
        {
            ScenarioContext.SetupOnly("leaving the colony for the main menu");
            return QuitToMainMenu();
        }

        /// <summary>The pause menu's Quit, then the main menu once it is up.</summary>
        internal static IEnumerator QuitToMainMenu()
        {
            Kit.Pause();
            // What the pause menu's Quit does once its loading overlay is up.
            PauseScreen.TriggerQuitGame();
            yield return Wait.Until(() => Game.Instance == null && MainMenu.Instance != null && MainMenu.Instance.isActiveAndEnabled
                && MainMenu.Instance.Button_NewGame != null, 240f, "the main menu");
            yield return Kit.Frames(20);
            OniProbe.Ui.CloseDialogs();
        }

        /// <summary>
        /// After the scenario, deletes the saves of the colony it started (the folder the game named after a name no folder
        /// had), never the launch's save or its folder. Needs no colony: the runner loads the launch's save after it.
        /// </summary>
        private static void DeleteNewColonyAfter()
        {
            ScenarioContext.OnCleanup(() =>
            {
                string home = Runner.LaunchSavePath;
                string path = ScenarioContext.Values.TryGetValue(NewSaveKey, out object v) ? v as string : null;
                if (string.IsNullOrEmpty(path))
                {
                    path = SaveLoader.GetActiveSaveFilePath();
                }
                if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(home) || SamePath(path, home))
                {
                    return;
                }
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                string homeDir = Path.GetDirectoryName(Path.GetFullPath(home));
                // A new colony's folder is under the local saves, or under the cloud saves when the game keeps them there.
                bool underSaves = new[] { SaveLoader.GetSavePrefix(), SaveLoader.GetCloudSavePrefix() }.Where(p => !string.IsNullOrEmpty(p))
                    .Select(p => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                    .Any(p => dir != null && dir.StartsWith(p + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
                if (underSaves && !SamePath(dir, homeDir))
                {
                    if (Directory.Exists(dir))
                    {
                        Directory.Delete(dir, true);
                        ScenarioContext.Note("deleted the new colony's saves (" + Path.GetFileName(dir) + ")");
                    }
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            });
        }

        private static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

        // ------------------------------------------------------------------------------------------------
        // New Game
        // ------------------------------------------------------------------------------------------------

        // The window opens on the cluster the main menu's settings hold (the last one used), or on a failed start's setup.
        [Given("the game's default cluster is chosen for a new game")]
        public static IEnumerator DefaultCluster() => Run(() =>
        {
            ScenarioContext.SetupOnly("choosing the cluster of the next new game");
            CustomGameSettings settings = CustomGameSettings.Instance;
            Expect.That(MainMenu.Instance != null && settings != null, "not at the main menu");
            ColonyCatalog.EnsureClusterLevels();
            string id = Klei.CustomSettings.CustomGameSettingConfigs.ClusterLayout.id;
            bool had = settings.CurrentQualityLevelsBySetting.TryGetValue(id, out string old);
            // Put back only on this main menu's settings: a colony (or the next main menu) has its own.
            ScenarioContext.OnCleanup(() =>
            {
                if (settings == null || CustomGameSettings.Instance != settings || Game.Instance != null)
                {
                    return;
                }
                if (had)
                {
                    settings.SetQualitySetting(Klei.CustomSettings.CustomGameSettingConfigs.ClusterLayout, old);
                }
                else
                {
                    settings.CurrentQualityLevelsBySetting.Remove(id);
                }
            });
            settings.SetQualitySetting(Klei.CustomSettings.CustomGameSettingConfigs.ClusterLayout, ProcGen.WorldGenSettings.ClusterDefaultName);
        });

        [When("the player clicks New Game")]
        public static IEnumerator ClickNewGame() => ClickNewGameBody();

        private static IEnumerator ClickNewGameBody()
        {
            MainMenu menu = MainMenu.Instance;
            Expect.That(menu != null && menu.Button_NewGame != null, "not at the main menu");
            menu.Button_NewGame.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(15);
        }

        [When("the player opens the New colony window")]
        public static IEnumerator OpenWindow() => OpenWindowBody();

        internal static IEnumerator OpenWindowBody()
        {
            yield return ClickNewGameBody();
            NcWindow w = NcWindow.Current;
            Expect.That(w != null, "New Game opened no New colony window" + GameScreensSeen());
            string wanted = ProcGen.WorldGenSettings.ClusterDefaultName;
            Expect.That(w.Setup.ClusterId == wanted, "the New colony window opened on " + w.Setup.ClusterId + ", not the game's default cluster " + wanted
                + (w.Service.LastStartFailed ? " (it reopened a failed start's setup)" : ""));
            ScenarioContext.Values[FirstKey] = w.Setup.Clone();
        }

        [Then("one New colony window is open")]
        public static IEnumerator OneWindow() => Run(() =>
        {
            NcWindow[] windows = UnityEngine.Object.FindObjectsOfType<NcWindow>().Where(x => x.isActiveAndEnabled).ToArray();
            Expect.That(windows.Length == 1 && NcWindow.Current != null, windows.Length + " New colony windows are open" + GameScreensSeen());
        });

        [Then("no New colony window is open")]
        public static IEnumerator NoWindow() => Run(() =>
        {
            int n = UnityEngine.Object.FindObjectsOfType<NcWindow>().Count(x => x.isActiveAndEnabled);
            Expect.That(n == 0 && NcWindow.Current == null, n + " New colony window(s) are open");
        });

        [Then("none of the game's own setup screens is open")]
        public static IEnumerator NoGameScreens() => Run(() =>
        {
            List<string> open = GameScreens();
            Expect.That(open.Count == 0, "the game's own setup screens are open too: " + string.Join(", ", open.ToArray()));
        });

        [Then("one of the game's own setup screens is open")]
        public static IEnumerator GameScreenOpen() => Run(() =>
        {
            List<string> open = GameScreens();
            Expect.That(open.Count == 1, open.Count == 0 ? "no game setup screen is open after New Game" : "several game setup screens are open: " + string.Join(", ", open.ToArray()));
        });

        /// <summary>The game's new-game flow screens that are open (the world generation screen is not one the player sets up).</summary>
        private static List<string> GameScreens() =>
            UnityEngine.Object.FindObjectsOfType<NewGameFlowScreen>().Where(s => s.isActiveAndEnabled && !(s is WorldGenScreen))
                .Select(s => s.GetType().Name).ToList();

        private static string GameScreensSeen()
        {
            List<string> open = GameScreens();
            return open.Count == 0 ? "" : "; the game's own screens are open: " + string.Join(", ", open.ToArray());
        }

        // ------------------------------------------------------------------------------------------------
        // In the window
        // ------------------------------------------------------------------------------------------------

        private static NcWindow Window()
        {
            NcWindow w = NcWindow.Current;
            if (w == null)
            {
                throw new StepFailed("no New colony window is open" + GameScreensSeen());
            }
            return w;
        }

        private static ColonySetup First() =>
            ScenarioContext.Values.TryGetValue(FirstKey, out object v) && v is ColonySetup s ? s : throw new StepFailed("the window's first setup was not noted (open it with \"the player opens the New colony window\")");

        private static string StartWorld(ColonySetup s) => s.StartIndex >= 0 ? s.Asteroids[s.StartIndex].World : "(none)";

        private static int Pois(NcWindow w, ColonySetup s) => w.Service.MapPoiCount(s);

        [When("the player picks another cluster's starting asteroid in the New colony window")]
        public static IEnumerator PickCluster() => PickClusterBody();

        private static IEnumerator PickClusterBody()
        {
            NcWindow w = Window();
            ClusterInfo current = w.Service.Cluster(w.Setup.ClusterId);
            ClusterInfo other = w.Service.Clusters()
                .Where(c => current != null && c.Category == current.Category && c.Id != current.Id && c.FixedSeed == -1
                    && c.RequiredDlcs.All(d => string.IsNullOrEmpty(d) || d == DlcManager.EXPANSION1_ID) && c.StartWorld != StartWorld(w.Setup))
                .OrderBy(c => c.MenuOrder).FirstOrDefault();
            Expect.That(other != null, "no other cluster of the same kind as " + w.Setup.ClusterId + " to pick");
            Click(w.StartAsteroidButton.gameObject);
            yield return Kit.Frames(3);
            Expect.That(w.Modal.IsOpen, "the starting asteroid button opened nothing");
            UiButton tile = Labelled(w.Modal.transform, UiText.Plain(other.Name));
            Expect.That(tile != null, "the starting asteroid choice has no tile " + UiText.Plain(other.Name) + "; it shows: " + string.Join(", ", Labels(w.Modal.transform).ToArray()));
            Click(tile.gameObject);
            yield return Kit.Frames(3);
            Expect.That(w.Setup.ClusterId == other.Id, "picking " + UiText.Plain(other.Name) + " left the window on " + w.Setup.ClusterId);
            ScenarioContext.Note("picked " + UiText.Plain(other.Name) + " (" + other.Id + ")");
        }

        // Count sliders: the chip unfolds under the pointer; a slider moved and Apply makes one change.
        [When("^the player (raises|lowers) the (asteroid|point of interest) count by (\\d+) in the New colony window$")]
        public static IEnumerator ChangeCount(string way, string what, int by) =>
            SetCount(what, w => (what == "asteroid" ? w.Setup.Asteroids.Count : Pois(w, w.Setup)) + (way == "raises" ? by : -by));

        [When("^the player sets the (asteroid|point of interest) count to (\\d+) in the New colony window$")]
        public static IEnumerator SetCountTo(string what, int to) => SetCount(what, w => to);

        private static IEnumerator SetCount(string what, Func<NcWindow, int> target)
        {
            NcWindow w = Window();
            NcCounts counts = w.Counts;
            Expect.That(counts != null, "the New colony window has no count sliders (they are Spaced Out only)");
            string key = what == "asteroid" ? "asteroids" : "pois";
            int want = target(w);
            ExecuteEvents.Execute(counts.gameObject, Pointer(), ExecuteEvents.pointerEnterHandler);
            yield return Kit.Frames(3);
            Expect.That(counts.Expanded, "the count chip did not unfold under the pointer");
            Expect.That(want <= counts.MaxOf(key), "the " + what + " slider goes up to " + counts.MaxOf(key) + "; wanted " + want);
            counts.SetPending(key, want);
            Expect.That(counts.PendingOf(key) == want, "the " + what + " slider stopped at " + counts.PendingOf(key) + "; wanted " + want);
            Expect.That(!counts.ApplyButton.Disabled, "Apply is disabled after moving the " + what + " slider to " + want);
            Click(counts.ApplyButton.gameObject);
            yield return Kit.Frames(3);
        }

        [When("the player clicks Reroll in the New colony window")]
        public static IEnumerator ClickReroll() => ClickRerollBody();

        private static IEnumerator ClickRerollBody()
        {
            NcWindow w = Window();
            Expect.That(!w.RerollButton.Disabled, "Reroll is disabled on " + w.Setup.ClusterId);
            ScenarioContext.Values[BeforeRerollKey] = w.Setup.Clone();
            Click(w.RerollButton.gameObject);
            yield return Kit.Frames(3);
        }

        [When("the player turns on every content pack in the New colony window")]
        public static IEnumerator AllPacks() => AllPacksBody();

        private static IEnumerator AllPacksBody()
        {
            NcWindow w = Window();
            Click(w.ContentButton.gameObject);
            yield return Kit.Frames(3);
            Expect.That(w.Panels.View == "content", "the Content button opened " + (w.Panels.View ?? "nothing"));
            foreach (string id in w.Panels.PackSwitches.Keys.ToList())
            {
                UiSwitch sw = w.Panels.PackSwitches[id];
                if (sw != null && !sw.On && !sw.Disabled)
                {
                    Click(sw.gameObject);
                    yield return Kit.Frames(2);
                }
            }
            List<string> off = w.Panels.PackSwitches.Where(kv => kv.Value != null && !kv.Value.On && !kv.Value.Disabled).Select(kv => kv.Key).ToList();
            Expect.That(off.Count == 0, "content packs still off: " + string.Join(", ", off.ToArray()));
            yield return ClickOk(w);
        }

        [When("the player ticks a story trait that is not on in the New colony window")]
        public static IEnumerator TickAnyStory() => TickStory(null);

        [When("the player ticks the {string} story trait in the New colony window")]
        public static IEnumerator TickNamedStory(string name) => TickStory(name);

        private static IEnumerator TickStory(string name)
        {
            NcWindow w = Window();
            Click(w.StoriesButton.gameObject);
            yield return Kit.Frames(3);
            Expect.That(w.Panels.View == "stories", "the story traits button opened " + (w.Panels.View ?? "nothing"));
            List<StoryInfo> stories = w.Service.Stories(w.Panels.Draft);
            StoryInfo story = name != null
                ? stories.FirstOrDefault(s => string.Equals(UiText.Plain(s.Name), name, StringComparison.OrdinalIgnoreCase))
                : stories.FirstOrDefault(s => !s.SetPiece && s.Unavailable == null && !NcPanels.StoryOn(w.Panels.Draft, s));
            Expect.That(story != null, (name != null ? "no story trait " + name : "no story trait left to tick") + "; the sheet lists: "
                + string.Join(", ", stories.Select(s => UiText.Plain(s.Name) + (NcPanels.StoryOn(w.Panels.Draft, s) ? " (on)" : "")).ToArray()));
            Expect.That(story.Unavailable == null, UiText.Plain(story.Name) + " cannot be ticked: " + UiText.Plain(story.Unavailable));
            if (!NcPanels.StoryOn(w.Panels.Draft, story))
            {
                UiButton tile = Labelled(w.Modal.transform, UiText.Plain(story.Name));
                Expect.That(tile != null, "the story traits sheet shows no tile " + UiText.Plain(story.Name));
                // Its check box toggles (a set-piece the cluster brings has a Keep switch instead).
                UiButton tick = tile.GetComponentsInChildren<UiButton>(true).FirstOrDefault(b => b != tile && b.gameObject.name == "Toggle");
                UiSwitch keep = tile.GetComponentInChildren<UiSwitch>(true);
                Expect.That(tick != null || keep != null, "the tile " + UiText.Plain(story.Name) + " has no check box");
                Click(tick != null ? tick.gameObject : keep.gameObject);
                yield return Kit.Frames(3);
                Expect.That(NcPanels.StoryOn(w.Panels.Draft, story), "clicking the check box of " + UiText.Plain(story.Name) + " left it off");
            }
            ScenarioContext.Note("ticked " + UiText.Plain(story.Name) + " (" + story.Id + ")");
            yield return ClickOk(w);
        }

        [When("the player removes the Temporal Tear from the New colony window's list")]
        public static IEnumerator RemoveTear() => RemoveTearBody();

        private static IEnumerator RemoveTearBody()
        {
            NcWindow w = Window();
            int tear = w.Setup.Pois.FindIndex(p => p.Type == TearType);
            Expect.That(tear >= 0, "the setup on " + w.Setup.ClusterId + " has no Temporal Tear");
            // The starmap opens hidden, and the points of interest with it: the player shows it first.
            if (w.MapHidden)
            {
                UiButton show = Labelled(w.Map.transform, NcText.ShowStarmap);
                Expect.That(show != null, "the hidden starmap has no Show starmap button");
                Click(show.gameObject);
                yield return Kit.Frames(3);
                Expect.That(!w.MapHidden, "the starmap is still hidden after Show starmap");
            }
            Click(w.List.Tab(1).Button.gameObject);
            yield return Kit.Frames(3);
            NcPoiRow row = w.List.PoiRowOf(tear);
            Expect.That(row != null, "the points of interest list shows no row for the Temporal Tear");
            ExecuteEvents.Execute(row.gameObject, Pointer(), ExecuteEvents.pointerEnterHandler);
            yield return Kit.Frames(2);
            Expect.That(row.RemoveButton.gameObject.activeInHierarchy, "the Temporal Tear's row shows no remove button under the pointer");
            Click(row.RemoveButton.gameObject);
            yield return Kit.Frames(3);
            Expect.That(!w.Setup.Pois.Exists(p => p.Type == TearType), "the Temporal Tear is still in the setup after its remove button");
        }

        private static IEnumerator ClickOk(NcWindow w)
        {
            Expect.That(w.Modal.Buttons.TryGetValue(NcText.Ok, out UiButton ok) && ok != null, "the sheet has no OK button");
            Click(ok.gameObject);
            yield return Kit.Frames(3);
            Expect.That(!w.Modal.IsOpen, "the sheet stayed open after OK");
        }

        // ------------------------------------------------------------------------------------------------
        // What the window shows
        // ------------------------------------------------------------------------------------------------

        [Then("the New colony window keeps the starting asteroid it had")]
        public static IEnumerator SameStart() => Run(() =>
        {
            NcWindow w = Window();
            ColonySetup first = First();
            Expect.That(w.Setup.StartIndex >= 0, "the setup has no starting asteroid");
            Expect.That(StartWorld(w.Setup) == StartWorld(first), "the starting asteroid is " + StartWorld(w.Setup) + "; it was " + StartWorld(first));
        });

        [Then("the New colony window shows other outer asteroids and points of interest than before the reroll")]
        public static IEnumerator RerollChanged() => Run(() =>
        {
            NcWindow w = Window();
            ColonySetup before = ScenarioContext.Values.TryGetValue(BeforeRerollKey, out object v) && v is ColonySetup s ? s : throw new StepFailed("no Reroll was clicked");
            Expect.That(w.Setup.Seed != before.Seed, "the seed stayed " + before.Seed);
            string outerBefore = Outer(before), outerAfter = Outer(w.Setup);
            Expect.That(outerBefore != outerAfter, "the outer asteroids stayed the same: " + outerAfter);
            string poisBefore = PoiLayout(before), poisAfter = PoiLayout(w.Setup);
            Expect.That(poisBefore != poisAfter, "the points of interest stayed the same: " + poisAfter);
        });

        [Then("the New colony window keeps its asteroid and point of interest counts")]
        public static IEnumerator SameCounts() => Run(() =>
        {
            NcWindow w = Window();
            ColonySetup before = ScenarioContext.Values.TryGetValue(BeforeRerollKey, out object v) && v is ColonySetup s ? s : First();
            Expect.That(w.Setup.Asteroids.Count == before.Asteroids.Count && Pois(w, w.Setup) == Pois(w, before),
                "the window lists " + w.Setup.Asteroids.Count + " asteroids and " + Pois(w, w.Setup) + " points of interest; before: " + before.Asteroids.Count + " and " + Pois(w, before));
        });

        private static string Outer(ColonySetup s) =>
            string.Join("; ", s.Asteroids.Where(a => !a.IsStart).Select(a => a.World + "@" + a.Hex.R + "," + a.Hex.Q).ToArray());

        private static string PoiLayout(ColonySetup s) =>
            string.Join("; ", s.Pois.Select(p => p.Type + "@" + p.Hex.R + "," + p.Hex.Q).ToArray());

        [Then("^the New colony window lists (\\d+) more (asteroids|points of interest) than at first$")]
        public static IEnumerator ListsMore(int more, string what) => Run(() =>
        {
            NcWindow w = Window();
            ColonySetup first = First();
            bool asteroids = what == "asteroids";
            int now = asteroids ? w.Setup.Asteroids.Count : Pois(w, w.Setup);
            int was = asteroids ? first.Asteroids.Count : Pois(w, first);
            Expect.That(now == was + more, "the window lists " + now + " " + what + "; at first " + was + ", want " + (was + more));
            Expect.That(w.List.Tab(asteroids ? 0 : 1).Count == now.ToString(), "the " + what + " tab shows " + w.List.Tab(asteroids ? 0 : 1).Count + "; the setup has " + now);
        });

        [Then("^the New colony window lists (\\d+) (asteroids?|points? of interest)$")]
        public static IEnumerator Lists(int count, string what) => Run(() =>
        {
            NcWindow w = Window();
            bool asteroids = what.StartsWith("asteroid", StringComparison.Ordinal);
            int now = asteroids ? w.Setup.Asteroids.Count : Pois(w, w.Setup);
            Expect.That(now == count, "the window lists " + now + " " + what + "; want " + count);
        });

        [Then("the New colony window shows an error")]
        public static IEnumerator ShowsError() => Run(() =>
        {
            NcWindow w = Window();
            List<SetupProblem> errors = w.Service.Validate(w.Setup).FindAll(p => p.Severity == ProblemSeverity.Error);
            Expect.That(errors.Count > 0, "the setup has no error; its band shows: " + (w.BandText ?? "nothing"));
            Expect.That(!string.IsNullOrEmpty(w.BandText), "the setup has the error " + errors[0].Code + " but the band above the map shows nothing");
            ScenarioContext.Note("error " + errors[0].Code + ": " + UiText.Plain(w.BandText));
        });

        [Then("the New colony window's Start button is disabled")]
        public static IEnumerator StartDisabled() => Run(() =>
        {
            NcWindow w = Window();
            Expect.That(w.StartButton.Disabled, "Start is enabled; the band shows: " + (w.BandText ?? "nothing"));
        });

        [Then("the New colony window has the {string} story trait on")]
        public static IEnumerator StoryOn(string name) => Run(() =>
        {
            NcWindow w = Window();
            List<StoryInfo> stories = w.Service.Stories(w.Setup);
            StoryInfo story = stories.FirstOrDefault(s => string.Equals(UiText.Plain(s.Name), name, StringComparison.OrdinalIgnoreCase));
            Expect.That(story != null, "no story trait " + name + " in the window");
            Expect.That(NcPanels.StoryOn(w.Setup, story), name + " is off; on: "
                + string.Join(", ", stories.Where(s => NcPanels.StoryOn(w.Setup, s)).Select(s => UiText.Plain(s.Name)).ToArray()));
        });

        // ------------------------------------------------------------------------------------------------
        // Presets
        // ------------------------------------------------------------------------------------------------

        private static string PresetKey(string name) => "new colony: preset " + name;

        private static string PresetPath(string name) => Path.Combine(ColonyPresets.RootPath, ColonyPresets.SafeName(name) + ".txt");

        /// <summary>Deletes the preset file after the scenario, or puts back the one that was there.</summary>
        private static void ForgetPresetAfter(string name)
        {
            string path = PresetPath(name);
            string old = File.Exists(path) ? File.ReadAllText(path) : null;
            ScenarioContext.OnCleanup(() =>
            {
                if (old != null)
                {
                    File.WriteAllText(path, old);
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            });
        }

        private static IEnumerator OpenPresetsItem(NcWindow w, string label)
        {
            Click(w.PresetsButton.gameObject);
            yield return Kit.Frames(3);
            Expect.That(w.Presets.IsOpen, "the Presets button opened no list");
            Transform layer = w.WindowRect.Find("PresetsLayer");
            UiButton item = layer != null ? Labelled(layer, label) : null;
            Expect.That(item != null, "the presets list has no item " + label);
            Click(item.gameObject);
            yield return Kit.Frames(3);
            Expect.That(w.Modal.IsOpen, label + " opened nothing");
        }

        [When("the player saves the New colony setup as the preset {string}")]
        public static IEnumerator SavePreset(string name) => SavePresetBody(name);

        private static IEnumerator SavePresetBody(string name)
        {
            NcWindow w = Window();
            ForgetPresetAfter(name);
            yield return OpenPresetsItem(w, NcText.PresetSave);
            TMP_InputField field = w.Modal.Body.GetComponentInChildren<TMP_InputField>(true);
            Expect.That(field != null, "the save dialog has no name field");
            field.text = name;
            yield return Kit.Frames(2);
            Expect.That(w.Modal.Buttons.TryGetValue(NcText.Save, out UiButton save) && save != null && !save.Disabled, "the save dialog's Save button is missing or disabled for the name " + name);
            string code = w.Service.ToCode(w.Setup);
            Click(save.gameObject);
            yield return Kit.Frames(3);
            Expect.That(File.Exists(PresetPath(name)), "no preset file " + PresetPath(name) + " after Save; the band shows: " + (w.BandText ?? "nothing"));
            ScenarioContext.Values[PresetKey(name)] = code;
        }

        [When("the player loads the preset {string} in the New colony window")]
        public static IEnumerator LoadPreset(string name) => LoadPresetBody(name);

        private static IEnumerator LoadPresetBody(string name)
        {
            NcWindow w = Window();
            Click(w.PresetsButton.gameObject);
            yield return Kit.Frames(3);
            Expect.That(w.Presets.IsOpen, "the Presets button opened no list");
            NcPresetRow row = w.WindowRect.GetComponentsInChildren<NcPresetRow>(true).FirstOrDefault(r => r.preset != null && r.preset.Name == ColonyPresets.SafeName(name));
            Expect.That(row != null, "the presets list has no " + name + "; it lists: " + string.Join(", ", w.Presets.Listed.Select(p => p.Name).ToArray()));
            ExecuteEvents.Execute(row.gameObject, Pointer(), ExecuteEvents.pointerClickHandler);
            yield return Kit.Frames(3);
        }

        // The settings code a player shares is the preset file's text (or Copy's clipboard, left alone in a test run).
        [When("the player imports the settings code of the preset {string} as the preset {string}")]
        public static IEnumerator ImportPreset(string from, string name) => ImportPresetBody(from, name);

        private static IEnumerator ImportPresetBody(string from, string name)
        {
            NcWindow w = Window();
            string path = PresetPath(from);
            Expect.That(File.Exists(path), "no preset file " + path);
            string code = File.ReadAllText(path).Trim();
            ForgetPresetAfter(name);
            yield return OpenPresetsItem(w, NcText.PresetImport);
            TMP_InputField[] fields = w.Modal.Body.GetComponentsInChildren<TMP_InputField>(true);
            Expect.That(fields.Length >= 2, "the import dialog has " + fields.Length + " text fields; want the code and the name");
            fields[0].text = code;
            fields[1].text = name;
            yield return Kit.Frames(2);
            Expect.That(w.Modal.Buttons.TryGetValue(NcText.Import, out UiButton import) && import != null && !import.Disabled,
                "the import dialog's Import button is missing or disabled; it says: " + string.Join(" | ", w.Modal.Body.GetComponentsInChildren<LocText>(true).Select(t => t.text).Where(t => !string.IsNullOrEmpty(t)).ToArray()));
            Click(import.gameObject);
            yield return Kit.Frames(3);
        }

        [Then("the New colony window shows the setup saved as the preset {string}")]
        public static IEnumerator ShowsPreset(string name) => Run(() =>
        {
            NcWindow w = Window();
            string saved = ScenarioContext.Values.TryGetValue(PresetKey(name), out object v) ? v as string : null;
            Expect.That(saved != null, "the preset " + name + " was not saved in this scenario");
            string now = w.Service.ToCode(w.Setup);
            Expect.That(now == saved, "the window's setup (" + w.Setup.ClusterId + ", seed " + w.Setup.Seed + ", " + w.Setup.Asteroids.Count + " asteroids) is not the one saved as " + name
                + "; codes " + Short(now) + " and " + Short(saved));
        });

        [Then("the preset {string} is in the New colony window's presets")]
        public static IEnumerator PresetListed(string name) => Run(() =>
        {
            List<ColonyPreset> all = ColonyPresets.List();
            Expect.That(all.Exists(p => p.Name == ColonyPresets.SafeName(name)), "the presets are: " + string.Join(", ", all.Select(p => p.Name).ToArray()));
        });

        private static string Short(string code) => code == null ? "null" : code.Length <= 40 ? code : code.Substring(0, 20) + "..." + code.Substring(code.Length - 16);

        // ------------------------------------------------------------------------------------------------
        // Start
        // ------------------------------------------------------------------------------------------------

        [When("the player starts the colony and embarks with the offered Duplicants")]
        public static IEnumerator StartAndEmbark() => StartAndEmbarkBody();

        private static IEnumerator StartAndEmbarkBody()
        {
            yield return StartToDuplicantSelection();
            yield return Embark();
        }

        /// <summary>Start in the open New colony window, then world generation, until the colony start's Duplicant selection is up.</summary>
        internal static IEnumerator StartToDuplicantSelection()
        {
            NcWindow w = Window();
            Expect.That(!w.StartButton.Disabled, "Start is disabled; the band shows: " + (w.BandText ?? "nothing"));
            ScenarioContext.Values[StartedKey] = w.Setup.Clone();
            DeleteNewColonyAfter();
            Click(w.StartButton.gameObject);
            yield return Kit.Frames(5);
            Expect.That(NcWindow.Current == null, "the New colony window stayed open after Start; the band shows: " + (w.BandText ?? "nothing"));
            // World generation, then the Duplicant selection; a failed generation reports its reason.
            float end = Time.realtimeSinceStartup + 900f;
            MinionSelectScreen select = null;
            while (true)
            {
                string failure = ColonyGeneration.LastFailure;
                Expect.That(failure == null, "world generation failed: " + failure);
                select = UnityEngine.Object.FindObjectOfType<MinionSelectScreen>();
                if (select != null && select.isActiveAndEnabled && select.proceedButton != null && select.proceedButton.isInteractable)
                {
                    break;
                }
                Expect.That(Time.realtimeSinceStartup < end, "no Duplicant selection within 900 s of Start");
                yield return null;
            }
            yield return Kit.Frames(10);
        }

        /// <summary>The colony start's Embark button, then the new colony once loaded and first saved.</summary>
        internal static IEnumerator Embark()
        {
            MinionSelectScreen select = UnityEngine.Object.FindObjectOfType<MinionSelectScreen>();
            Expect.That(select != null && select.isActiveAndEnabled, "no Duplicant selection is open");
            Expect.That(select.proceedButton.isInteractable, "the Embark button is disabled");
            select.proceedButton.SignalClick(KKeyCode.Mouse0);
            yield return Wait.Until(() => Game.Instance != null && !Game.Instance.IsLoading() && SpeedControlScreen.Instance != null && GameClock.Instance != null
                && ClusterManager.Instance != null && Kit.Dupes().Count > 0, 300f, "the new colony with its Duplicants");
            string path = SaveLoader.GetActiveSaveFilePath();
            ScenarioContext.Values[NewSaveKey] = path;
            // The game saves a new colony once its welcome message shows: let that save finish before leaving.
            float saveEnd = Time.realtimeSinceStartup + 120f;
            while (!string.IsNullOrEmpty(path) && !File.Exists(path) && Time.realtimeSinceStartup < saveEnd)
            {
                yield return null;
            }
            // Its preview picture is written after it: deleted before that, the folder would come back with the picture alone.
            string preview = string.IsNullOrEmpty(path) ? null : Path.ChangeExtension(path, ".png");
            while (preview != null && !File.Exists(preview) && Time.realtimeSinceStartup < saveEnd)
            {
                yield return null;
            }
            yield return Kit.Frames(30);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                ScenarioContext.Note("the new colony's first save did not appear (" + path + ")");
            }
        }

        private static ColonySetup Started() =>
            ScenarioContext.Values.TryGetValue(StartedKey, out object v) && v is ColonySetup s ? s : throw new StepFailed("no colony was started from the window");

        private static string NoPrefix(string path) => path == null ? "" : path.Contains("::") ? path.Substring(path.IndexOf("::", StringComparison.Ordinal) + 2) : path;

        [Then("the new colony's starting asteroid is the one chosen in the window")]
        public static IEnumerator NewStart() => Run(() =>
        {
            ColonySetup started = Started();
            WorldContainer start = ClusterManager.Instance.GetStartWorld();
            string want = StartWorld(started);
            Expect.That(start != null, "the new colony has no starting asteroid");
            Expect.That(start.worldName == want || NoPrefix(start.worldName) == NoPrefix(want), "the new colony starts on " + start.worldName + "; the window had " + want);
        });

        [Then("the new colony has as many asteroids as chosen in the window")]
        public static IEnumerator NewCount() => Run(() =>
        {
            ColonySetup started = Started();
            List<WorldContainer> worlds = ClusterManager.Instance.WorldContainers.Where(x => x != null && !x.IsModuleInterior).ToList();
            Expect.That(worlds.Count == started.Asteroids.Count, "the new colony has " + worlds.Count + " asteroids (" + string.Join(", ", worlds.Select(x => NoPrefix(x.worldName)).ToArray())
                + "); the window had " + started.Asteroids.Count);
        });

        [Then("the new colony has the story traits chosen in the window")]
        public static IEnumerator NewStories() => Run(() =>
        {
            ColonySetup started = Started();
            CustomGameSettings settings = CustomGameSettings.Instance;
            List<string> chosen = started.Stories.Where(id => settings.StorySettings.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
            List<string> now = settings.GetCurrentStories().OrderBy(id => id, StringComparer.Ordinal).ToList();
            Expect.That(chosen.SequenceEqual(now), "the new colony has the story traits " + string.Join(", ", now.ToArray()) + "; the window had " + string.Join(", ", chosen.ToArray()));
        });

        // ------------------------------------------------------------------------------------------------
        // Base game (a launch without Spaced Out)
        // ------------------------------------------------------------------------------------------------

        private static bool SpacedOutOnly(ClusterInfo c) =>
            c.Id.StartsWith("expansion1::", StringComparison.Ordinal) || c.RequiredDlcs.Contains(DlcManager.EXPANSION1_ID);

        [Then("the New colony window offers only base-game clusters")]
        public static IEnumerator OnlyBaseGameClusters() => Run(() =>
        {
            List<ClusterInfo> offered = Window().Service.Clusters();
            Expect.That(offered.Count > 0, "the New colony window offers no cluster at all");
            List<string> spacedOut = offered.Where(SpacedOutOnly).Select(c => UiText.Plain(c.Name) + " (" + c.Id + ")").ToList();
            Expect.That(spacedOut.Count == 0, "the window offers " + spacedOut.Count + " Spaced Out cluster(s) in the base game: " + string.Join(", ", spacedOut.Take(8).ToArray()));
            ScenarioContext.Note(offered.Count + " clusters offered");
        });

        [Then("the new colony is a base-game colony with one asteroid")]
        public static IEnumerator NewIsBaseGame() => Run(() =>
        {
            Expect.That(!Game.IsDlcActiveForCurrentSave(DlcManager.EXPANSION1_ID), "the new colony has Spaced Out content");
            List<WorldContainer> worlds = ClusterManager.Instance.WorldContainers.Where(x => x != null && !x.IsModuleInterior).ToList();
            Expect.That(worlds.Count == 1, "the new colony has " + worlds.Count + " asteroids: " + string.Join(", ", worlds.Select(x => NoPrefix(x.worldName)).ToArray()));
        });

        // ------------------------------------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------------------------------------

        private static PointerEventData Pointer() => new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };

        /// <summary>A left click as the pointer gives it (a disabled button ignores it).</summary>
        private static void Click(GameObject go)
        {
            Expect.That(go != null && go.activeInHierarchy, "the control to click is not shown");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerClickHandler);
        }

        /// <summary>The button whose own label (its "Label" text) reads <paramref name="label"/>.</summary>
        private static UiButton Labelled(Transform root, string label) =>
            root.GetComponentsInChildren<UiButton>(false).FirstOrDefault(b => LabelOf(b) == label);

        private static IEnumerable<string> Labels(Transform root) =>
            root.GetComponentsInChildren<UiButton>(false).Select(LabelOf).Where(s => !string.IsNullOrEmpty(s));

        private static string LabelOf(UiButton b)
        {
            if (b.Label != null)
            {
                return b.Label.text;
            }
            Transform t = b.transform.Find("Label");
            LocText text = t != null ? t.GetComponent<LocText>() : null;
            return text != null ? text.text : null;
        }

        private static IEnumerator Run(System.Action check)
        {
            check();
            yield break;
        }
    }
}
