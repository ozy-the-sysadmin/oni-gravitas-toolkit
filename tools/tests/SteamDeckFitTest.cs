// GravitasToolkit SteamDeck, windows at the Deck size (SteamDeckFitTest). Load a colony at 1280x800:
// start -Width 1280 -Height 800 -NoMinimize. The machine is treated as a Steam Deck (SteamDeck.ForceDeck).
// Checks: at the Deck sizes 140 % and 125 %, Priorities, Schedule, Consumables and the Load screen opened from the pause
// menu show their title bar and close button fully on screen; the game's size back (option or feature off) gives the
// windows their own scale back; the pinned resources' and diagnostics' "See all" windows end above the tool bar at the Deck
// size and get their own height back at the game's size; before the colony has started (Duplicant selection) the game's own size applies.
// arg: "" = all checks; "shot:jobs" | "shot:schedule" | "shot:consumables" | "shot:load" = leave that open for a
// screenshot (then run with "close"); "deck" = treat the machine as a Deck at 125 % (run on the main menu before a new
// game); "select" = on the real Duplicant selection of a new game (after "deck", then ClusterSetupTest "start"): the
// game's own size, Embark and Back fully on screen.
using System.Collections;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class SteamDeckFitTest
    {
        private static readonly Vector3[] c = new Vector3[4];
        private static readonly FieldInfo GameStarted = typeof(Game).GetField("gameStarted", BindingFlags.Instance | BindingFlags.NonPublic);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SteamDeckFit", output);
            if (arg == "deck")
            {
                SetOpt("SteamDeck=true", null);
                SetOpt("SteamDeckUiSize=Large", null);
                SteamDeck.ForceDeck(true);
                r.Check(SteamDeck.ActiveOnDeck, "treated as a Deck");
                r.Summary();
                yield break;
            }
            if (arg == "select")
            {
                yield return Select(r);
                r.Summary();
                yield break;
            }
            if (!r.Require(Game.Instance != null && ManagementMenu.Instance != null, "in a colony"))
            {
                r.Summary();
                yield break;
            }
            r.Info($"screen {Screen.width}x{Screen.height}");
            yield return CloseAll();
            if (arg == "close")
            {
                Restore();
                r.Summary();
                yield break;
            }
            SetOpt("SteamDeck=true", null);
            SetOpt("SteamDeckUiSize=Large", null);
            SteamDeck.ForceDeck(true);
            yield return Kit.Frames(3);
            if (arg.StartsWith("shot:"))
            {
                yield return Open(arg.Substring(5));
                r.Summary();
                yield break;
            }
            foreach (string size in new[] { "Larger", "Large" })
            {
                SetOpt("SteamDeckUiSize=" + size, null);
                yield return Kit.Frames(3);
                foreach (string name in new[] { "jobs", "schedule", "consumables", "load" })
                {
                    yield return Open(name);
                    OnScreen(r, name, size + " " + name);
                    yield return CloseAll();
                }
            }
            yield return Undo(r);
            yield return SeeAll(r);
            yield return NotStarted(r);
            Restore();
            r.Summary();
        }

        private static void Restore()
        {
            SteamDeck.ForceDeck(null);
            SetOpt("SteamDeckUiSize=Large", null);
            SetOpt("SteamDeck=true", null);
        }

        private static KScreen Window(string name)
        {
            switch (name)
            {
                case "jobs":
                    return ManagementMenu.Instance.jobsScreen;
                case "schedule":
                    return ManagementMenu.Instance.scheduleScreen;
                case "consumables":
                    return ManagementMenu.Instance.consumablesScreen;
                default:
                    return Object.FindObjectOfType<LoadScreen>();
            }
        }

        private static IEnumerator Open(string name)
        {
            switch (name)
            {
                case "jobs":
                    ManagementMenu.Instance.OpenPriorities();
                    break;
                case "schedule":
                    ManagementMenu.Instance.OpenSchedule();
                    break;
                case "consumables":
                    ManagementMenu.Instance.OpenConsumables();
                    break;
                default:
                    PauseScreen.Instance.Show(true);
                    yield return Kit.Frames(2);
                    typeof(PauseScreen).GetMethod("OnLoad", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(PauseScreen.Instance, null);
                    break;
            }
            yield return Kit.Frames(25);
        }

        private static IEnumerator CloseAll()
        {
            LoadScreen load = Object.FindObjectOfType<LoadScreen>();
            if (load != null)
            {
                load.Deactivate();
            }
            if (PauseScreen.Instance != null && PauseScreen.Instance.IsScreenActive())
            {
                PauseScreen.Instance.Show(false);
            }
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(2);
            Kit.Pause();
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static RectTransform Find(Transform t, string name)
        {
            foreach (Transform ch in t)
            {
                if (!ch.gameObject.activeSelf)
                {
                    continue;
                }
                if (ch.name == name)
                {
                    return (RectTransform)ch;
                }
                RectTransform deep = Find(ch, name);
                if (deep != null)
                {
                    return deep;
                }
            }
            return null;
        }

        private static bool Inside(Rect a) => a.xMin >= -0.5f && a.yMin >= -0.5f && a.xMax <= Screen.width + 0.5f && a.yMax <= Screen.height + 0.5f;

        private static void OnScreen(Report r, string name, string label)
        {
            KScreen screen = Window(name);
            if (!r.Require(screen != null && screen.IsScreenActive(), label + " open"))
            {
                return;
            }
            RectTransform title = Find(screen.transform, "Title");
            RectTransform close = Find(screen.transform, "CloseButton");
            if (!r.Require(title != null && close != null, label + ": title bar and close button found"))
            {
                return;
            }
            Rect t = ScreenRect(title), b = ScreenRect(close);
            r.Info($"{label}: title {t}, close {b}, scale {title.lossyScale.x:F3}");
            r.Check(Inside(t), label + ": title bar fully on screen", t.ToString());
            r.Check(Inside(b), label + ": close button fully on screen", b.ToString());
        }

        /// <summary>The game's size back (option, then feature off): the shrunk Priorities window gets its own scale back.</summary>
        private static IEnumerator Undo(Report r)
        {
            RectTransform jobs = (RectTransform)ManagementMenu.Instance.jobsScreen.transform;
            yield return Open("jobs");
            r.Check(jobs.localScale.x < 0.999f, "Priorities shrunk at the Deck size", jobs.localScale.x.ToString("F3"));
            SetOpt("SteamDeckUiSize=Game", null);
            yield return Kit.Frames(4);
            r.Near(1f, jobs.localScale.x, 0.0001f, "game's size: Priorities at its own scale");
            r.Equal(0, DeckScreen.FittedCount, "game's size: nothing shrunk");
            SetOpt("SteamDeckUiSize=Large", null);
            yield return Kit.Frames(4);
            r.Check(jobs.localScale.x < 0.999f, "Deck size again, window still open: shrunk again", jobs.localScale.x.ToString("F3"));
            SetOpt("SteamDeck=false", null);
            yield return Kit.Frames(4);
            r.Near(1f, jobs.localScale.x, 0.0001f, "feature off: Priorities at its own scale");
            r.Equal(0, DeckScreen.FittedCount, "feature off: nothing shrunk");
            SetOpt("SteamDeck=true", null);
            yield return CloseAll();
            SteamDeck.ForceDeck(false);
            yield return Open("jobs");
            r.Near(1f, jobs.localScale.x, 0.0001f, "not a Deck: Priorities at its own scale");
            yield return CloseAll();
            SteamDeck.ForceDeck(true);
            yield return Kit.Frames(3);
        }

        /// <summary>The "See all" windows hang from the top right as tall as the side panel: at the Deck size they end above the tool bar.</summary>
        private static IEnumerator SeeAll(Report r)
        {
            SetOpt("SteamDeckUiSize=Large", null);
            yield return Kit.Frames(3);
            float bar = ScreenRect((RectTransform)ToolMenu.Instance.transform).yMax;
            foreach (ShowOptimizedKScreen screen in new ShowOptimizedKScreen[] { AllResourcesScreen.Instance, AllDiagnosticsScreen.Instance })
            {
                string name = screen.GetType().Name;
                RectTransform window = (RectTransform)screen.transform;
                screen.Show(true);
                yield return Kit.Frames(25);
                Rect at = ScreenRect(window);
                r.Info($"{name}: {at}, tool bar top {bar:F1}");
                r.Check(at.yMin >= bar, name + ": ends above the tool bar", at.ToString());
                r.Check(Inside(at), name + ": fully on screen", at.ToString());
                SetOpt("SteamDeckUiSize=Game", null);
                yield return Kit.Frames(4);
                float own = window.sizeDelta.y;
                SetOpt("SteamDeckUiSize=Large", null);
                yield return Kit.Frames(25);
                r.Check(window.sizeDelta.y < own - 1f, name + ": shorter at the Deck size than its own", window.sizeDelta.y + " vs " + own);
                screen.Show(false);
                yield return Kit.Frames(2);
            }
        }

        /// <summary>The new game's Duplicant selection: the game's own size, Embark and Back on screen.</summary>
        private static IEnumerator Select(Report r)
        {
            MinionSelectScreen screen = Object.FindObjectOfType<MinionSelectScreen>();
            if (!r.Require(screen != null && SteamDeck.ActiveOnDeck, "Duplicant selection open, treated as a Deck"))
            {
                yield break;
            }
            yield return Kit.Frames(25);
            KCanvasScaler scaler = screen.GetComponentInParent<Canvas>().rootCanvas.GetComponent<KCanvasScaler>();
            float game = KPlayerPrefs.HasKey(KCanvasScaler.UIScalePrefKey) ? KPlayerPrefs.GetFloat(KCanvasScaler.UIScalePrefKey) / 100f : 1f;
            r.Check(!Game.Instance.GameStarted(), "colony not started yet");
            r.Equal(0f, DeckScreen.Override, "no Deck size during the selection");
            r.Near(game, scaler.GetUserScale(), 0.001f, "the game's own size");
            KButton embark = (KButton)typeof(CharacterSelectionController).GetField("proceedButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(screen);
            Rect e = ScreenRect((RectTransform)embark.transform), b = ScreenRect((RectTransform)screen.backButton.transform);
            r.Info($"embark {e}, back {b}");
            r.Check(Inside(e), "Embark fully on screen", e.ToString());
            r.Check(Inside(b), "Back fully on screen", b.ToString());
        }

        /// <summary>Duplicant selection runs before Game.GameStarted: the game's own size applies until it closes.</summary>
        private static IEnumerator NotStarted(Report r)
        {
            KCanvasScaler scaler = GameScreenManager.Instance.ssOverlayCanvas.GetComponentInParent<Canvas>().rootCanvas.GetComponent<KCanvasScaler>();
            float game = KPlayerPrefs.HasKey(KCanvasScaler.UIScalePrefKey) ? KPlayerPrefs.GetFloat(KCanvasScaler.UIScalePrefKey) / 100f : 1f;
            r.Near(1.25f, scaler.GetUserScale(), 0.001f, "colony started: Deck size");
            GameStarted.SetValue(Game.Instance, false);
            yield return Kit.Frames(3);
            r.Equal(0f, DeckScreen.Override, "not started: no Deck size");
            r.Near(game, scaler.GetUserScale(), 0.001f, "not started: the game's own size");
            GameStarted.SetValue(Game.Instance, true);
            yield return Kit.Frames(3);
            r.Near(1.25f, scaler.GetUserScale(), 0.001f, "started: Deck size back");
        }
    }
}
