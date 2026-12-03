// New colony (option "ClusterSetup"): the main-menu entry and the window's exits. Replaces the test of the old
// Customize Cluster dialog (removed in stage A). Front end only. arg: ';'-separated steps.
//   entry            New Game (MainMenu.NewGame) opens the New colony window instead of the game's setup screens; Cancel closes it
//   escape           Esc on the window closes it
//   gamescreens      the More menu's "Use the game's setup screens" closes the window and opens the game's own first screen
//   start[:<code>]   opens the window (optionally with a settings code pasted into the seed field) and presses Start:
//                    the world generation screen appears; then waits for the Duplicant selection or a generation error
//   failed           after a failed generation, New Game reopens on the last setup with the message in the band
using System;
using System.Collections;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using UnityEngine;

namespace OniTests
{
    public static class ClusterSetupTest
    {
        private static IColonySetupService S => NewColonyFeature.Service;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ClusterSetup " + arg, output);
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
                switch (name)
                {
                    case "entry": body = Entry(r); break;
                    case "escape": body = EscapeCloses(r); break;
                    case "gamescreens": body = GameScreens(r); break;
                    case "start": body = Start(r, rest); break;
                    case "failed": body = Failed(r); break;
                    default: r.Check(false, "unknown step " + name); break;
                }
                if (body != null)
                {
                    yield return body;
                }
            }
            r.Summary();
        }

        private static IEnumerator OpenViaNewGame(Report r)
        {
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            if (!r.Require(MainMenu.Instance != null, "in the main menu"))
            {
                yield break;
            }
            if (!r.Require(S != null, "New colony option on"))
            {
                yield break;
            }
            MainMenu.Instance.NewGame();
            yield return Kit.Frames(5);
            r.Check(NcWindow.Current != null, "New Game opened the New colony window");
        }

        private static IEnumerator Entry(Report r)
        {
            yield return OpenViaNewGame(r);
            if (NcWindow.Current == null)
            {
                yield break;
            }
            r.Check(UnityEngine.Object.FindObjectOfType<ColonyDestinationSelectScreen>() == null, "the game's destination screen is not shown");
            NcWindow.Current.Close();
            yield return Kit.Frames(3);
            r.Check(NcWindow.Current == null, "Cancel closes it");
            r.Check(MainMenu.Instance != null && MainMenu.Instance.isActiveAndEnabled, "main menu back");
        }

        private static IEnumerator EscapeCloses(Report r)
        {
            yield return OpenViaNewGame(r);
            if (NcWindow.Current == null)
            {
                yield break;
            }
            NcWindow.Current.Escape();
            yield return Kit.Frames(3);
            r.Check(NcWindow.Current == null, "Esc closes the window");
        }

        private static IEnumerator GameScreens(Report r)
        {
            yield return OpenViaNewGame(r);
            if (NcWindow.Current == null)
            {
                yield break;
            }
            NcWindow.Current.UseGameScreens();
            bool[] ok = { false };
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ModeSelectScreen>() != null
                || UnityEngine.Object.FindObjectOfType<ClusterCategorySelectionScreen>() != null
                || UnityEngine.Object.FindObjectOfType<ColonyDestinationSelectScreen>() != null, 10f, ok);
            r.Check(NcWindow.Current == null, "window closed");
            r.Check(ok[0], "the game's own setup screens opened");
        }

        private static IEnumerator Start(Report r, string code)
        {
            yield return OpenViaNewGame(r);
            NcWindow win = NcWindow.Current;
            if (win == null)
            {
                yield break;
            }
            if (!string.IsNullOrEmpty(code))
            {
                // A seed number or a settings code, as a preset import would take it.
                if (int.TryParse(code, out int seedNumber))
                {
                    win.Edit("seed", s => win.Service.SetSeed(s, seedNumber), false);
                }
                else if (win.Service.TryParseCode(code, out ColonySetup parsed, out _))
                {
                    win.Replace("code", parsed);
                }
                r.Check(win.History.CanUndo, "code applied", win.Setup.ClusterId + " seed " + win.Setup.Seed);
            }
            string cluster = win.Setup.ClusterId;
            int seed = win.Setup.Seed;
            if (!r.Require(!win.StartButton.Disabled, "Start enabled"))
            {
                yield break;
            }
            win.StartButton.Press();
            yield return Kit.Frames(5);
            r.Check(NcWindow.Current == null, "window closed by Start");
            r.Check(UnityEngine.Object.FindObjectOfType<WorldGenScreen>() != null, "world generation screen shown");
            r.Info("generating " + cluster + " seed " + seed);
            bool[] done = { false };
            // LastStartFailed holds from Start until the colony loads: only the main menu coming back means a failure.
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() != null
                || (MainMenu.Instance != null && UnityEngine.Object.FindObjectOfType<WorldGenScreen>() == null), 600f, done);
            r.Check(done[0], "generation finished within 10 minutes");
            r.Check(UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() != null, "Duplicant selection reached",
                ColonyGeneration.LastStartFailed ? "generation failed (setup kept)" : null);
        }

        private static IEnumerator Failed(Report r)
        {
            if (!ColonyGeneration.LastStartFailed || ColonyGeneration.LastFailure == null)
            {
                r.Info("no failed generation recorded: nothing to check");
                yield break;
            }
            ColonySetup last = ColonyGeneration.LastStarted;
            yield return OpenViaNewGame(r);
            NcWindow win = NcWindow.Current;
            if (win == null)
            {
                yield break;
            }
            r.Equal(last.ClusterId, win.Setup.ClusterId, "reopened on the last setup's cluster");
            r.Equal(last.Seed, win.Setup.Seed, "and seed");
            r.Equal((string)NcText.LastStartFailed, win.BandText, "the band says the generation failed");
            r.Equal(ColonyGeneration.LastFailure, win.BandDetail, "the reason behind its \"?\"");
            win.Close();
        }
    }
}
