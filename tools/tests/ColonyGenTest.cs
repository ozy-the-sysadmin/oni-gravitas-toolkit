// New colony: real world generations from set-ups built in code, started through the window's Start button, then the
// generated colony is compared with the set-up. arg: ';'-separated steps. The test times out at 320 s, so generation is
// started by one call and waited for by others ("wait" returns early; call it again).
//   start:<scenario>[:<clusterId>@<seed>]   main menu: New Game, the scenario's set-up replaces the window's, Start
//       scenarios: plain (no change), mix (swap, move, duplicate, resize, geysers, traits, showers, light, POIs, radius,
//       Demolior time), landmarks (Tear opener and teleporter far end moved, a duplicate of the start world),
//       classic#<n> (the n-th Classic cluster, chosen traits, game settings changed), fail (start asteroid at 25 %),
//       ui (through the window's controls: toolbar start, Reroll, sliders, a story on, a pack off), cap (asteroids at the cap)
//   wait[:<s>]       waits for Duplicant selection or the generation error dialog (whose text is printed and confirmed)
//   embark:<name>    Duplicant selection: save path ToolkitTest\<name>.sav, Embark; waits for the colony
//   verify           compares the colony with the last started set-up (hexes, worlds, sizes, traits, showers, light,
//                    geysers, landmarks, POIs with capacity/refill, settings, stories, mixing, Demolior time)
//   save:<name> / load:<name> / menu      save to ToolkitTest, load it in the session, quit (paused) to the main menu
//   code             round trip of the last started set-up's settings code (any scene)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Klei.CustomSettings;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using UnityEngine;

namespace OniTests
{
    public static class ColonyGenTest
    {
        private static IColonySetupService S => NewColonyFeature.Service;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ColonyGen " + arg, output);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0)
                {
                    continue;
                }
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                r.Info("> " + step);
                IEnumerator body = null;
                try
                {
                    switch (name)
                    {
                        case "start": body = Start(r, rest); break;
                        case "wait": body = Wait(r, rest.Length > 0 ? float.Parse(rest) : 280f); break;
                        case "embark": body = Embark(r, rest); break;
                        case "verify": Verify(r, S.LastStarted, true); break;
                        case "gameflow": body = GameFlow(r); break;
                        case "verifycode":
                        {
                            // After a relaunch (LastStarted is gone): the set-up from its settings code.
                            r.Check(S.TryParseCode(rest, out ColonySetup parsed, out string error), "code parses", error);
                            Verify(r, parsed, true);
                            break;
                        }
                        case "verifygame":
                        {
                            // The game's own flow: the colony must be what the window would have predicted for this cluster and seed.
                            CustomGameSettings cgs = CustomGameSettings.Instance;
                            ColonySetup predicted = S.Create(cgs.GetCurrentClusterLayout().filePath, cgs.GetCurrentWorldgenSeed(), S.CreateFromCurrentSettings());
                            r.Check(!ColonyGeneration.LastStartFailed || ColonyGeneration.LastStarted == null, "no New colony start pending");
                            Verify(r, predicted, false);
                            break;
                        }
                        case "save":
                            string saved = SaveLoader.Instance.Save(Kit.SaveDir + rest + ".sav", false, false);
                            r.Check(File.Exists(Kit.SaveDir + rest + ".sav"), "saved " + saved);
                            break;
                        case "load":
                            body = Load(r, rest);
                            break;
                        case "menu":
                            Kit.Pause();
                            PauseScreen.TriggerQuitGame();
                            r.Info("quitting to the main menu");
                            break;
                        case "code": Code(r); break;
                        case "newgame-off": body = NewGameOff(r); break;
                        default: r.Check(false, "unknown step " + name); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                if (body != null)
                {
                    yield return body;
                }
            }
            r.Summary();
        }

        // ------------------------------------------------------------------------------------------------
        // Building set-ups
        // ------------------------------------------------------------------------------------------------

        private static ColonySetup Base(string spec)
        {
            ColonySetup setup = S.CreateFromCurrentSettings();
            if (!string.IsNullOrEmpty(spec))
            {
                string[] p = spec.Split('@');
                setup = S.Create(p[0], p.Length > 1 ? int.Parse(p[1]) : setup.Seed, setup);
            }
            return setup;
        }

        private static ColonySetup Build(Report r, string scenario, string spec)
        {
            string kind = scenario;
            int n = 0;
            int c = scenario.IndexOf('#');
            if (c > 0)
            {
                kind = scenario.Substring(0, c);
                n = int.Parse(scenario.Substring(c + 1));
            }
            switch (kind)
            {
                case "plain": return Base(spec);
                case "mix": return Mix(r, Base(spec));
                case "landmarks": return Landmarks(r, Base(spec));
                case "classic": return Classic(r, n);
                case "base":
                {
                    // Works without Spaced Out too: one asteroid's own choices only.
                    ColonySetup s = Base(spec);
                    int i = s.StartIndex;
                    s.Asteroids[i].TraitsChosen = true;
                    s.Asteroids[i].Traits = S.RandomTraits(s, i, new System.Random(11));
                    s.Asteroids[i].SizePercent = 110;
                    GeyserTypeInfo g = S.GeyserTypes(s).FirstOrDefault(x => x.Unavailable == null);
                    if (g != null)
                    {
                        s.Asteroids[i].Geysers.Added[g.Id] = 1;
                    }
                    S.Refresh(s);
                    r.Info("start traits [" + Join(s.Asteroids[i].Traits) + "], 110 %, geyser " + g?.Id);
                    return s;
                }
                case "fail":
                {
                    ColonySetup s = Base(spec);
                    s.Asteroids[s.StartIndex].SizePercent = 25;
                    S.Refresh(s);
                    return s;
                }
                case "radius":
                {
                    // radius#<n>: the cluster's own set-up on a starmap of radius n (the slider's top is 40).
                    ColonySetup s = Base(spec);
                    s.Radius = n;
                    S.Refresh(s);
                    r.Info("radius " + s.Radius + ", " + s.Asteroids.Count + " asteroids, " + s.Pois.Count + " points of interest");
                    return s;
                }
            }
            r.Check(false, "unknown scenario " + scenario);
            return null;
        }

        private static int Outer(ColonySetup s, int skip = 0)
        {
            for (int i = 0; i < s.Asteroids.Count; i++)
            {
                if (!s.Asteroids[i].IsStart && skip-- <= 0)
                {
                    return i;
                }
            }
            return -1;
        }

        private static ColonySetup Mix(Report r, ColonySetup s)
        {
            System.Random random = new System.Random(7);
            s.Radius += 1;
            S.Refresh(s);
            int start = s.StartIndex;
            // (b) another asteroid in an outer slot, and an outer asteroid moved to a pinned hex.
            int swap = Outer(s, 0);
            WorldChoice choice = S.WorldChoices(s, swap).FirstOrDefault(w => w.Unavailable == null && !w.IsCurrent && !s.Asteroids.Exists(a => a.World == w.World.Path));
            if (choice != null)
            {
                S.SetWorld(s, swap, choice.World.Path);
                r.Info("swap #" + swap + " -> " + choice.World.Path);
            }
            int moved = Outer(s, 1);
            HexPos? free = S.NearestFreeHex(s, new HexPos(-(s.Radius - 2), s.Radius - 2));
            if (free.HasValue)
            {
                s.Asteroids[moved].Hex = free.Value;
                s.Asteroids[moved].Pinned = true;
                r.Info("moved #" + moved + " to " + free.Value);
            }
            // (c) a duplicate of an outer asteroid, with its own traits.
            int copy = S.AddAsteroid(s, s.Asteroids[Outer(s, 2)].World, null);
            s.Asteroids[copy].TraitsChosen = true;
            s.Asteroids[copy].Traits = S.RandomTraits(s, copy, random);
            r.Info("duplicate #" + copy + " " + s.Asteroids[copy].World + " traits [" + string.Join(", ", s.Asteroids[copy].Traits.ToArray()) + "]");
            // (d) sizes.
            s.Asteroids[Outer(s, 3)].SizePercent = 80;
            s.Asteroids[Outer(s, 4)].SizePercent = 125;
            // (e) start asteroid: two extra geysers, chosen traits, showers, light, radiation, northern lights.
            AsteroidSetup st = s.Asteroids[start];
            GeyserTypeInfo geyser = S.GeyserTypes(s).FirstOrDefault(g => g.Unavailable == null && g.Id == "steam") ?? S.GeyserTypes(s).First(g => g.Unavailable == null);
            st.Geysers.Added[geyser.Id] = 2;
            st.TraitsChosen = true;
            st.Traits = S.RandomTraits(s, start, random);
            SeasonInfo season = S.Seasons(s, start).FirstOrDefault(x => x.Unavailable == null && x.Showers.Count > 0);
            st.Seasons = season != null ? new List<string> { season.Id } : new List<string>();
            List<FixedLevelInfo> sun = S.FixedLevels(ColonyCatalog.SunlightCategory);
            List<FixedLevelInfo> rad = S.FixedLevels(ColonyCatalog.RadiationCategory);
            st.Sunlight = sun[sun.Count - 1].Id;
            st.Radiation = rad[0].Id;
            st.NorthernLights = ColonyCatalog.NorthernLightsLevels[1];
            r.Info("start: geyser " + geyser.Id + " x2, traits [" + string.Join(", ", st.Traits.ToArray()) + "], season " + season?.Id + ", " + st.Sunlight + ", " + st.Radiation + ", " + st.NorthernLights);
            // (g) a harvestable field added with capacity and refill, and a seeded one moved.
            PoiTypeInfo field = S.PoiTypes(s).FirstOrDefault(p => p.IsHarvestable && !p.IsTear);
            if (field != null)
            {
                HexPos? at = S.NearestFreeHex(s, new HexPos(1, -1));
                int added = S.AddPoi(s, field.Id, at);
                s.Pois[added].CapacityKg = (float)Math.Round(field.CapacityMaxKg * 1.5f);
                s.Pois[added].RefillCycles = 42f;
                r.Info("poi added " + field.Id + " at " + s.Pois[added].Hex + " capacity " + s.Pois[added].CapacityKg + " refill 42");
            }
            int seeded = s.Pois.FindIndex(p => p.Source >= 0 && p.Type != ColonyCatalog.TearPrefab);
            if (seeded >= 0)
            {
                HexPos? to = S.NearestFreeHex(s, new HexPos(2, 2));
                if (to.HasValue)
                {
                    s.Pois[seeded].Hex = to.Value;
                    s.Pois[seeded].Pinned = true;
                    s.Pois[seeded].RefillCycles = 7f;
                    r.Info("poi moved " + s.Pois[seeded].Type + " to " + to.Value);
                }
            }
            // (h) Demolior 350 cycles when the cluster can have it.
            if (S.Stories(s).Exists(x => x.Id.Contains("Demolior") && x.Unavailable == null))
            {
                StoryInfo demolior = S.Stories(s).First(x => x.Id.Contains("Demolior"));
                if (!demolior.ClusterBrings)
                {
                    s.Stories.Add(demolior.Id);
                }
                S.SetDemoliorCycles(s, 350);
                r.Info("Demolior story " + demolior.Id + " (cluster brings it: " + demolior.ClusterBrings + "), 350 cycles");
            }
            S.Refresh(s);
            return s;
        }

        private static ColonySetup Landmarks(Report r, ColonySetup s)
        {
            int tear = -1;
            int far = -1;
            for (int i = 0; i < s.Asteroids.Count; i++)
            {
                List<string> lm = S.LandmarksOf(s, i);
                if (lm.Contains(ColonyLandmarks.TearOpener)) tear = i;
                if (lm.Contains(ColonyLandmarks.Teleporter)) far = i;
            }
            r.Info("own: Tear opener on #" + tear + ", teleporter far end on #" + far);
            // A copy of the start world as an outer asteroid.
            int copy = S.AddAsteroid(s, s.Asteroids[s.StartIndex].World, null);
            r.Info("copy of the start world #" + copy);
            if (tear >= 0)
            {
                int to = Enumerable.Range(0, s.Asteroids.Count).FirstOrDefault(i => i != tear && !s.Asteroids[i].IsStart && i != far && S.LandmarkUnavailable(s, i, ColonyLandmarks.TearOpener) == null);
                MoveLandmark(s, ColonyLandmarks.TearOpener, tear, to);
                r.Info("Tear opener #" + tear + " -> #" + to);
            }
            if (far >= 0)
            {
                int to = Enumerable.Range(0, s.Asteroids.Count).Reverse().FirstOrDefault(i => i != far && !s.Asteroids[i].IsStart && !S.LandmarksOf(s, i).Contains(ColonyLandmarks.TearOpener)
                    && S.LandmarkUnavailable(s, i, ColonyLandmarks.Teleporter) == null);
                MoveLandmark(s, ColonyLandmarks.Teleporter, far, to);
                r.Info("teleporter far end #" + far + " -> #" + to);
            }
            S.Refresh(s);
            return s;
        }

        private static void MoveLandmark(ColonySetup s, string id, int from, int to)
        {
            List<string> a = S.LandmarksOf(s, from);
            a.Remove(id);
            s.Asteroids[from].Landmarks = a;
            List<string> b = S.LandmarksOf(s, to);
            if (!b.Contains(id))
            {
                b.Add(id);
            }
            s.Asteroids[to].Landmarks = b;
        }

        private static ColonySetup Classic(Report r, int n)
        {
            List<ClusterInfo> classic = S.Clusters().Where(c => c.Category == 1).ToList();
            ClusterInfo cluster = classic[Math.Min(n, classic.Count - 1)];
            ColonySetup s = S.Create(cluster.Id, 4242, S.CreateFromCurrentSettings());
            r.Info("classic cluster " + cluster.Id + " (" + classic.Count + " classic clusters)");
            s.Asteroids[s.StartIndex].TraitsChosen = true;
            s.Asteroids[s.StartIndex].Traits = S.RandomTraits(s, s.StartIndex, new System.Random(3));
            foreach (SettingInfo setting in S.GameSettings(s))
            {
                if ((setting.Id == "CalorieBurn" || setting.Id == "ImmuneSystem" || setting.Id == "Morale") && setting.Levels.Count > 1)
                {
                    s.GameSettings[setting.Id] = setting.Levels[0].Id;
                }
            }
            S.Refresh(s);
            r.Info("preset now " + S.Preset(s));
            return s;
        }

        /// <summary>
        /// The window's own controls, as a player uses them: the toolbar's starting asteroid (Folia's), Reroll, the radius
        /// slider (+3, counts following per ring) then a few more points of interest, a story trait on, a pack off.
        /// </summary>
        private static ColonySetup UiEdits(Report r, NcWindow win)
        {
            if (!DlcManager.FeatureClusterSpaceEnabled())
            {
                r.Check(false, "ui scenario needs Spaced Out");
                return null;
            }
            ClusterInfo now = S.Cluster(win.Setup.ClusterId);
            ClusterInfo other = S.Cluster("expansion1::clusters/ForestStartCluster")
                ?? S.Clusters().FirstOrDefault(c => c.Id != now.Id && c.Category == now.Category && c.FixedSeed == -1);
            win.Cards.OpenStartPicker();
            win.Cards.PickCluster(other.Id);
            r.Equal(other.Id, win.Setup.ClusterId, "toolbar start: " + other.Id);
            int seed = win.Setup.Seed;
            win.RerollAll();
            r.Check(win.Setup.Seed != seed, "Reroll: seed " + seed + " -> " + win.Setup.Seed);
            r.Info("after Reroll: " + Join(win.Setup.Asteroids.Select(a => a.World)));

            int radius = win.Setup.Radius;
            win.Counts.Show();
            win.Counts.SetPending("radius", radius + 3);
            int asteroids = win.Counts.PendingOf("asteroids");
            int pois = win.Counts.PendingOf("pois") + 4;
            win.Counts.SetPending("pois", pois);
            win.Counts.Apply();
            r.Equal(radius + 3, win.Setup.Radius, "sliders: radius");
            r.Equal(asteroids, win.Setup.Asteroids.Count, "sliders: asteroids followed the radius");
            r.Equal(pois, S.MapPoiCount(win.Setup), "sliders: points of interest");

            StoryInfo story = S.Stories(win.Setup).FirstOrDefault(st => st.Unavailable == null && !st.ClusterBrings && !win.Setup.Stories.Contains(st.Id)
                && !st.Id.Contains("Demolior"));
            if (story != null)
            {
                win.StoriesButton.Press();
                win.Panels.ToggleStory(story.Id);
                win.Modal.Buttons[NcText.Ok].Press();
                r.Check(win.Setup.Stories.Contains(story.Id), "story trait on through its window: " + story.Id);
            }
            // A pack off through the Content window: OK takes that pack's asteroids and stories with it.
            SettingInfo pack = S.MixingSettings(win.Setup).FirstOrDefault(m => m.Kind == SettingKind.ContentPack && m.Unavailable == null
                && win.Setup.Mixing.TryGetValue(m.Id, out string level) && level == ColonyCatalog.Enabled);
            if (pack != null)
            {
                int before = win.Setup.Asteroids.Count;
                win.ContentButton.Press();
                win.Panels.SetPack(pack.Id, false);
                win.Panels.ApplyContent();
                r.Info("pack off: " + pack.Id + ", asteroids " + before + " -> " + win.Setup.Asteroids.Count + "; band: " + win.BandText);
                r.Check(!S.Validate(win.Setup).Exists(p => p.Severity == ProblemSeverity.Error), "no error after the pack went off");
            }
            r.Info("toolbar: " + win.StartAsteroidButton.Label.text + ", stories [" + Join(win.Setup.Stories) + "]");
            return win.Setup;
        }

        /// <summary>The asteroid slider at its cap (the option, 30 by default) and a radius to hold them.</summary>
        private static ColonySetup Cap(Report r, NcWindow win)
        {
            win.Counts.Show();
            win.Counts.SetPending("radius", Math.Min(win.Counts.MaxOf("radius"), 20));
            win.Counts.SetPending("asteroids", win.Counts.MaxOf("asteroids"));
            win.Counts.Apply();
            r.Equal(NcCounts.MostAsteroids, win.Setup.Asteroids.Count, "asteroids at the cap");
            r.Info("radius " + win.Setup.Radius + ", " + win.Setup.Asteroids.Count + " asteroids, " + S.MapPoiCount(win.Setup) + " points of interest");
            return win.Setup;
        }

        // ------------------------------------------------------------------------------------------------
        // Start, wait, embark
        // ------------------------------------------------------------------------------------------------

        private static IEnumerator Start(Report r, string rest)
        {
            string scenario = rest;
            string spec = null;
            int c = rest.IndexOf(':');
            if (c >= 0)
            {
                scenario = rest.Substring(0, c);
                spec = rest.Substring(c + 1);
            }
            if (!r.Require(MainMenu.Instance != null && S != null, "main menu, option on"))
            {
                yield break;
            }
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            MainMenu.Instance.NewGame();
            yield return Kit.Frames(3);
            NcWindow win = NcWindow.Current;
            if (!r.Require(win != null, "window open"))
            {
                yield break;
            }
            bool throughWindow = scenario == "ui" || scenario == "cap";
            ColonySetup setup = scenario == "ui" ? UiEdits(r, win) : scenario == "cap" ? Cap(r, win) : Build(r, scenario, spec);
            if (setup == null)
            {
                yield break;
            }
            if (!throughWindow)
            {
                win.Replace("test " + scenario, setup);
            }
            yield return Kit.Frames(2);
            r.Info("cluster " + setup.ClusterId + " seed " + setup.Seed + " radius " + setup.Radius + ", " + setup.Asteroids.Count + " asteroids, " + setup.Pois.Count + " POIs, changes " + S.ChangeCount(setup));
            foreach (SetupProblem p in S.Validate(setup))
            {
                r.Info("problem: " + p);
            }
            r.Info("code " + S.ToCode(setup));
            if (scenario != "fail" && !r.Require(!win.StartButton.Disabled, "Start enabled", win.BandText))
            {
                yield break;
            }
            win.StartButton.Press();
            yield return Kit.Frames(5);
            r.Check(NcWindow.Current == null, "window closed by Start");
            r.Check(UnityEngine.Object.FindObjectOfType<WorldGenScreen>() != null, "world generation screen shown");
        }

        private static IEnumerator Wait(Report r, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                if (UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() != null)
                {
                    r.Check(true, "Duplicant selection reached");
                    yield break;
                }
                ConfirmDialogScreen dialog = UnityEngine.Object.FindObjectOfType<ConfirmDialogScreen>();
                if (dialog != null && UnityEngine.Object.FindObjectOfType<WorldGenScreen>() != null)
                {
                    r.Info("generation error dialog: " + dialog.popupMessage.text);
                    r.Info("captured failure: " + ColonyGeneration.LastFailure);
                    r.Check(ColonyGeneration.LastStartFailed && ColonyGeneration.LastFailure != null, "the failure and its reason are kept");
                    dialog.OnSelect_OK();
                    yield break;
                }
                yield return Kit.RealSeconds(1f);
            }
            r.Info("still generating (call wait again)");
        }

        private static IEnumerator Embark(Report r, string name)
        {
            MinionSelectScreen screen = UnityEngine.Object.FindObjectOfType<MinionSelectScreen>();
            if (!r.Require(screen != null, "Duplicant selection"))
            {
                yield break;
            }
            SaveLoader.SetActiveSaveFilePath(Kit.SaveDir + name + ".sav");
            screen.OnProceed();
            bool[] ok = { false };
            yield return Kit.Until(() => Game.Instance != null && SaveGame.Instance != null && UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() == null
                && ClusterManager.Instance != null && Kit.Dupes().Count > 0, 120f, ok);
            r.Check(ok[0], "colony started");
            // The game's own initial save runs a few seconds after embark; a load before it ends crashes the sim.
            string path = Kit.SaveDir + name + ".sav";
            ok[0] = false;
            yield return Kit.Until(() => File.Exists(path), 30f, ok);
            r.Check(ok[0], "the game's initial save written");
            yield return Kit.RealSeconds(2f);
        }

        private static IEnumerator Load(Report r, string name)
        {
            string path = Kit.SaveDir + name + ".sav";
            if (!r.Require(File.Exists(path), "save exists " + path))
            {
                yield break;
            }
            Kit.Pause();
            yield return Kit.Frames(3);
            LoadScreen.DoLoad(path);
            r.Info("loading " + path + " (wait for the colony, then verify)");
        }

        // ------------------------------------------------------------------------------------------------
        // Verify
        // ------------------------------------------------------------------------------------------------

        private static string Join(IEnumerable<string> items) => string.Join(", ", (items ?? new string[0]).ToArray());

        /// <summary>Option off at start: nothing of New colony is patched and New Game opens the game's own first screen.</summary>
        private static IEnumerator NewGameOff(Report r)
        {
            r.Check(NewColonyFeature.Service == null, "no service (option off)");
            foreach (System.Reflection.MethodBase m in new System.Reflection.MethodBase[]
            {
                HarmonyLib.AccessTools.Method(typeof(MainMenu), "NewGame"),
                HarmonyLib.AccessTools.Method(typeof(ProcGenGame.WorldgenMixing), "DoWorldMixing"),
                HarmonyLib.AccessTools.Method(typeof(ProcGenGame.Cluster), "AssignClusterLocations"),
                HarmonyLib.AccessTools.Method(typeof(OfflineWorldGen), "OnError"),
                HarmonyLib.AccessTools.Method(typeof(HarvestablePOIConfigurator), "MakeConfiguration"),
                HarmonyLib.AccessTools.Method(typeof(LargeImpactorEvent), "GetImpactTime"),
            })
            {
                HarmonyLib.Patches info = HarmonyLib.Harmony.GetPatchInfo(m);
                List<string> owners = info == null ? new List<string>() : info.Owners.ToList();
                r.Check(!owners.Exists(o => o.Contains("GravitasToolkit")), "no GravitasToolkit patch on " + m.DeclaringType.Name + "." + m.Name, Join(owners));
            }
            MainMenu.Instance.NewGame();
            bool[] ok = { false };
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ModeSelectScreen>() != null, 10f, ok);
            r.Check(ok[0], "New Game opens the game's mode screen");
            r.Check(NcWindow.Current == null, "no New colony window");
        }

        /// <summary>The game's own screens (after the window's "Use the game's setup screens"): Survival, Spaced Out style, Launch.</summary>
        private static IEnumerator GameFlow(Report r)
        {
            bool[] ok = { false };
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ModeSelectScreen>() != null, 10f, ok);
            if (!r.Require(ok[0], "the game's mode screen"))
            {
                yield break;
            }
            UnityEngine.Object.FindObjectOfType<ModeSelectScreen>().OnClickSurvival();
            ok[0] = false;
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ClusterCategorySelectionScreen>() != null, 10f, ok);
            if (r.Check(ok[0], "the game's style screen"))
            {
                UnityEngine.Object.FindObjectOfType<ClusterCategorySelectionScreen>().OnClickOption(ProcGen.ClusterLayout.ClusterCategory.SpacedOutStyle);
            }
            ok[0] = false;
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ColonyDestinationSelectScreen>() != null, 10f, ok);
            if (!r.Require(ok[0], "the game's destination screen"))
            {
                yield break;
            }
            yield return Kit.Frames(10);
            r.Check(NcWindow.Current == null, "no New colony window");
            CustomGameSettings cgs = CustomGameSettings.Instance;
            r.Info("game's choice: " + cgs.GetCurrentClusterLayout()?.filePath + " seed " + cgs.GetCurrentWorldgenSeed());
            UnityEngine.Object.FindObjectOfType<ColonyDestinationSelectScreen>().LaunchClicked();
            yield return Kit.Frames(5);
            r.Check(UnityEngine.Object.FindObjectOfType<WorldGenScreen>() != null, "world generation screen shown");
        }

        private static void Verify(Report r, ColonySetup setup, bool settingsToo)
        {
            if (!r.Require(setup != null && ClusterManager.Instance != null, "a set-up was started and a colony is loaded"))
            {
                return;
            }
            CustomGameSettings settings = CustomGameSettings.Instance;
            r.Info("colony: loaded from a save " + SaveLoader.Instance.loadedFromSave + ", cycle " + GameClock.Instance.GetCycle() + ", game time " + GameClock.Instance.GetTime().ToString("F1"));
            r.Equal(setup.ClusterId, settings.GetCurrentClusterLayout()?.filePath, "cluster");
            r.Equal(setup.Seed, settings.GetCurrentWorldgenSeed(), "seed");
            bool spaced = DlcManager.FeatureClusterSpaceEnabled();
            List<WorldContainer> worlds = ClusterManager.Instance.WorldContainers.Where(w => !w.IsModuleInterior).ToList();
            r.Equal(setup.Asteroids.Count, worlds.Count, "asteroid count");
            if (spaced)
            {
                r.Equal(setup.Radius, ClusterGrid.Instance.numRings, "starmap radius");
            }
            Dictionary<int, List<string>> objects = WorldObjects();
            HashSet<WorldContainer> matched = new HashSet<WorldContainer>();
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup a = setup.Asteroids[i];
                WorldContainer w = spaced
                    ? worlds.FirstOrDefault(x => !matched.Contains(x) && x.GetComponent<ClusterGridEntity>().Location == new AxialI(a.Hex.R, a.Hex.Q))
                    : worlds.FirstOrDefault();
                string tag = "#" + i + " " + a.World;
                if (!r.Check(w != null, tag + " on its hex " + a.Hex))
                {
                    continue;
                }
                matched.Add(w);
                r.Info(tag + ": world " + w.id + " " + w.worldName + " size " + w.WorldSize + (w.IsStartWorld ? " START" : "") + " traits [" + Join(w.WorldTraitIds) + "] seasons [" + Join(w.GetSeasonIds())
                    + "] sun " + w.sunlightFixedTrait + " rad " + w.cosmicRadiationFixedTrait + " nl " + w.northernLightFixedTrait);
                r.Equal(a.World, w.worldName, tag + " world");
                r.Equal(a.IsStart, w.IsStartWorld, tag + " start");
                r.Check(new HashSet<string>(w.WorldTraitIds ?? new List<string>()).SetEquals(a.Traits), tag + " traits " + (a.TraitsChosen ? "(chosen)" : "(seed, as predicted)"),
                    "want [" + Join(a.Traits) + "] got [" + Join(w.WorldTraitIds) + "]");
                ProcGen.World data = ProcGen.SettingsCache.worlds.GetWorldData(a.World);
                if (data != null)
                {
                    Vector2I want = a.SizePercent == 100 ? data.worldsize
                        : new Vector2I(Math.Max(32, Mathf.RoundToInt(data.worldsize.x * a.SizePercent / 100f)), Math.Max(32, Mathf.RoundToInt(data.worldsize.y * a.SizePercent / 100f)));
                    r.Equal(want, w.WorldSize, tag + " size " + a.SizePercent + " %");
                }
                if (a.Seasons != null)
                {
                    List<string> got = (w.GetSeasonIds() ?? new List<string>()).Where(x => x != ColonyCatalog.SeasonLargeImpactor).ToList();
                    r.Check(new HashSet<string>(got).SetEquals(a.Seasons), tag + " meteor showers", "want [" + Join(a.Seasons) + "] got [" + Join(got) + "]");
                }
                if (a.Sunlight != null) r.Equal(a.Sunlight, w.sunlightFixedTrait, tag + " sunlight");
                if (a.Radiation != null) r.Equal(a.Radiation, w.cosmicRadiationFixedTrait, tag + " radiation");
                if (a.NorthernLights != null) r.Equal(a.NorthernLights, w.northernLightFixedTrait, tag + " northern lights");
                objects.TryGetValue(w.id, out List<string> here);
                here = here ?? new List<string>();
                foreach (KeyValuePair<string, int> g in a.Geysers.Added)
                {
                    int count = here.Count(x => x == "GeyserGeneric_" + g.Key);
                    GeyserSummary summary = S.Geysers(setup, i);
                    int own = summary.Guaranteed.Where(row => row.Prefabs.Contains("GeyserGeneric_" + g.Key)).Sum(row => row.Count);
                    r.Check(count >= g.Value, tag + " geyser " + g.Key + " at least " + g.Value + " added", "found " + count + " (own guaranteed rows with it: " + own + ")");
                }
                List<string> landmarks = S.LandmarksOf(setup, i);
                r.Info(tag + " landmarks [" + Join(landmarks) + "] objects: Tear opener " + here.Count(x => x == "TemporalTearOpener") + ", WarpPortal " + here.Count(x => x == "WarpPortal")
                    + ", WarpReceiver " + here.Count(x => x == "WarpReceiver") + ", gift shop " + here.Count(x => x.IndexOf("Gift", StringComparison.OrdinalIgnoreCase) >= 0)
                    + ", SapTree " + here.Count(x => x == "SapTree"));
                r.Equal(landmarks.Contains(ColonyLandmarks.TearOpener) ? 1 : 0, here.Count(x => x == "TemporalTearOpener"), tag + " Temporal Tear Opener");
                if (landmarks.Contains(ColonyLandmarks.Teleporter))
                {
                    r.Check(here.Contains("WarpPortal") || here.Contains("WarpReceiver"), tag + " teleporter far end");
                }
            }
            int receivers = objects.Values.Sum(l => l.Count(x => x == "WarpReceiver"));
            int portals = objects.Values.Sum(l => l.Count(x => x == "WarpPortal"));
            r.Info("teleporters in the colony: WarpPortal " + portals + ", WarpReceiver " + receivers);
            if (spaced)
            {
                int artifactsDropped = 0;
                foreach (PoiSetup p in setup.Pois)
                {
                    List<ClusterGridEntity> at = ClusterGrid.Instance.GetEntitiesOnCell(new AxialI(p.Hex.R, p.Hex.Q));
                    ClusterGridEntity entity = at.FirstOrDefault(e => e.PrefabID().Name == p.Type);
                    if (entity == null)
                    {
                        // A destroy-on-harvest artifact field (Russell's Teapot) drops its artifact into the hex at once and removes itself.
                        StarmapHexCellInventory inventory = at.Select(e => e.GetComponent<StarmapHexCellInventory>()).FirstOrDefault(x => x != null);
                        bool artifact = inventory != null && inventory.Items.Exists(i => i.IsEntity && Assets.GetPrefab(i.ID).HasTag(GameTags.Artifact));
                        if (artifact)
                        {
                            artifactsDropped++;
                        }
                        r.Check(artifact, "poi " + p.Type + " on " + p.Hex + (artifact ? " (became its artifact in the hex)" : ""), "there: " + Join(at.Select(e => e.PrefabID().Name)));
                        continue;
                    }
                    HarvestablePOIStates.Instance smi = entity.GetSMI<HarvestablePOIStates.Instance>();
                    if (p.CapacityKg != null)
                    {
                        r.Check(smi != null && Math.Abs(smi.configuration.GetMaxCapacity() - p.CapacityKg.Value) < 1f, "poi capacity " + p.CapacityKg, smi?.configuration.GetMaxCapacity().ToString());
                    }
                    if (p.RefillCycles != null)
                    {
                        r.Check(smi != null && Math.Abs(smi.configuration.GetRechargeTime() - p.RefillCycles.Value * 600f) < 1f, "poi refill " + p.RefillCycles + " cycles", smi?.configuration.GetRechargeTime().ToString());
                    }
                    // Left to the seed: the window shows what the game rolls on that hex.
                    if (p.CapacityKg == null && p.RefillCycles == null && smi != null && S.PoiRolls(setup, setup.Pois.IndexOf(p), out float kg, out float refill))
                    {
                        r.Check(Math.Abs(smi.configuration.GetMaxCapacity() - kg) < 1f && Math.Abs(smi.configuration.GetRechargeTime() - refill * 600f) < 1f,
                            "poi " + p.Type + " rolls as predicted", "predicted " + kg.ToString("F0") + " kg / " + refill.ToString("F1") + " c, got "
                            + smi.configuration.GetMaxCapacity().ToString("F0") + " kg / " + (smi.configuration.GetRechargeTime() / 600f).ToString("F1") + " c");
                    }
                }
                int extra = ClusterGrid.Instance.cellContents.Values.Sum(l => l.Count(e => e is HarvestablePOIClusterGridEntity || e is ArtifactPOIClusterGridEntity || e.PrefabID().Name == ColonyCatalog.TearPrefab));
                r.Equal(setup.Pois.Count, extra + artifactsDropped, "point of interest count");
            }
            if (!settingsToo)
            {
                return;
            }
            foreach (KeyValuePair<string, string> g in setup.GameSettings)
            {
                if (!settings.QualitySettings.TryGetValue(g.Key, out SettingConfig config) || g.Key == CustomGameSettingConfigs.DemoliorDifficulty.id)
                {
                    continue;
                }
                if (!DlcManager.IsAllContentSubscribed(config.required_content))
                {
                    continue;
                }
                r.Equal(g.Value, settings.GetCurrentQualitySetting(g.Key)?.id, "setting " + g.Key);
            }
            List<string> stories = settings.GetCurrentStories();
            foreach (string id in setup.Stories)
            {
                if (settings.StorySettings.ContainsKey(id))
                {
                    r.Check(stories.Contains(id), "story " + id + " on");
                }
            }
            foreach (string id in stories)
            {
                r.Check(setup.Stories.Contains(id), "story " + id + " was chosen");
            }
            foreach (KeyValuePair<string, string> m in setup.Mixing)
            {
                if (settings.MixingSettings.ContainsKey(m.Key))
                {
                    r.Equal(m.Value, settings.GetCurrentMixingSettingLevel(m.Key)?.id, "mixing " + m.Key);
                }
            }
            int cycles = S.DemoliorCycles(setup);
            if (setup.GameSettings.ContainsKey(CustomGameSettingConfigs.DemoliorDifficulty.id))
            {
                bool demolior = GameplayEventManager.Instance.GetGameplayEventInstance(Db.Get().GameplayEvents.LargeImpactor.Id) != null;
                r.Info("Demolior level " + settings.GetCurrentQualitySettingLevelId(CustomGameSettingConfigs.DemoliorDifficulty) + ", event present " + demolior + ", impact time "
                    + LargeImpactorEvent.GetImpactTime() / 600f + " cycles, want " + cycles);
                if (demolior && cycles > 0)
                {
                    r.Equal((float)cycles, LargeImpactorEvent.GetImpactTime() / 600f, "Demolior impact time in cycles");
                }
            }
        }

        /// <summary>World id -> prefab ids of live objects and of worldgen objects not spawned yet.</summary>
        private static Dictionary<int, List<string>> WorldObjects()
        {
            Dictionary<int, List<string>> result = new Dictionary<int, List<string>>();
            void Add(int world, string id)
            {
                if (!result.TryGetValue(world, out List<string> list))
                {
                    result[world] = list = new List<string>();
                }
                list.Add(id);
            }
            foreach (KPrefabID prefab in UnityEngine.Object.FindObjectsOfType<KPrefabID>())
            {
                string id = prefab.PrefabTag.Name;
                if (id.StartsWith("GeyserGeneric_") || id == "TemporalTearOpener" || id == "WarpPortal" || id == "WarpReceiver" || id == "SapTree" || id.IndexOf("Gift", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Add(prefab.gameObject.GetMyWorldId(), id);
                }
            }
            foreach (WorldGenSpawner.Spawnable s in SaveGame.Instance.worldGenSpawner.spawnables)
            {
                if (!s.isSpawned)
                {
                    Add(Grid.WorldIdx[s.cell], s.spawnInfo.id);
                }
            }
            return result;
        }

        private static void Code(Report r)
        {
            ColonySetup setup = S.LastStarted;
            if (!r.Require(setup != null, "a set-up was started"))
            {
                return;
            }
            string code = S.ToCode(setup);
            r.Check(S.TryParseCode(code, out ColonySetup parsed, out string error), "code parses", error);
            if (parsed != null)
            {
                r.Equal(code, S.ToCode(parsed), "code round trip");
                r.Equal(setup.Asteroids.Count, parsed.Asteroids.Count, "asteroids kept");
                r.Check(setup.Asteroids.Select(a => a.Hex).SequenceEqual(parsed.Asteroids.Select(a => a.Hex)), "hexes kept");
                r.Check(setup.Pois.Select(p => p.Type + p.Hex).SequenceEqual(parsed.Pois.Select(p => p.Type + p.Hex)), "points of interest kept");
            }
            r.Info("code " + code.Length + " chars, " + code.Substring(0, Math.Min(6, code.Length)) + "...");
        }
    }
}
