// GravitasToolkit SteamDeck, main menu (SteamDeckMainMenu). Start on the main menu: -MainMenu -Width 1280 -Height 800.
// The machine is treated as a Steam Deck (SteamDeck.ForceDeck); the controller is the test's own, its buttons pressed
// through KInputController.QueueControllerEvent as in SteamDeckTest.
// Checks: our menu shows with the game's column invisible and its DLC banners off; every button presses the game's
// own (checked on the game button's click handler, never by clicking: one of them quits); tile labels share a line;
// the D-pad moves the focus by direction, A presses the focused button (Options opens, then closed), not while a
// modal screen is open; the stick hides the focus and A is a click again; one news tile at a time, clear of our buttons
// with Moono's BRUTAL tile beside it; no Resume: New Game takes the card; option off, not a Deck or feature off gives the
// game's menu back.
// arg: "" = all checks; "shot" = leave our menu shown (Deck forced) for screenshots; "close" = put everything back.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class SteamDeckMainMenuTest
    {
        private static KInputController pad;
        private static readonly FieldInfo OnClick = typeof(KButton).GetField("onClick", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SteamDeckMainMenu", output);
            MainMenu menu = MainMenu.Instance;
            if (!r.Require(menu != null, "on the main menu"))
            {
                r.Summary();
                yield break;
            }
            if (arg == "close")
            {
                Restore();
                r.Summary();
                yield break;
            }
            SetOpt("SteamDeck=true", output);
            SetOpt("SteamDeckMainMenu=true", output);
            SteamDeck.ForceDeck(true);
            yield return Kit.RealSeconds(0.5f);
            if (arg == "shot")
            {
                r.Check(DeckMainMenu.Shown, "our menu is shown");
                r.Summary();
                yield break;
            }
            if (!r.Require(DeckMainMenu.Shown, "our menu is shown") || !r.Require(PrepareVirtualCursor(), "the game's virtual cursor found"))
            {
                Restore();
                r.Summary();
                yield break;
            }
            pad = new KInputController(true);
            pad.inputHandler = Global.GetInputManager().GetDefaultController().inputHandler;
            Hidden(r, menu);
            Mapping(r, menu);
            Lines(r);
            yield return Closet(r, menu);
            yield return Kit.RealSeconds(0.5f);
            News(r, menu);
            yield return Focus(r, menu);
            yield return NoResume(r, menu);
            yield return Off(r, menu);
            Restore();
            r.Summary();
        }

        private static void Restore()
        {
            DeckInput.Close();
            DeckInput.StickOverride = null;
            SteamDeck.ForceDeck(null);
            SetOpt("SteamDeckMainMenu=true", null);
            SetOpt("SteamDeckOnPc=false", null);
            SetOpt("SteamDeck=false", null);
            KInputManager.currentControllerIsGamepad = false;
        }

        private static void Hidden(Report r, MainMenu menu)
        {
            CanvasGroup group = menu.buttonParent.GetComponent<CanvasGroup>();
            r.Check(group != null && group.alpha == 0f && !group.blocksRaycasts && !group.interactable, "the game's column is invisible and takes no clicks");
            r.Check(!menu.logoGroup.activeSelf, "the DLC banners are hidden");
            r.Equal("", DeckHints.Shown, "no button bar on the main menu");
        }

        private static string Handlers(KButton button)
        {
            if (button == null)
            {
                return "none";
            }
            System.Delegate d = OnClick?.GetValue(button) as System.Delegate;
            return d == null ? "" : string.Join(",", d.GetInvocationList().Select(h => h.Method.Name));
        }

        private static string Label(KButton button) => button == null ? "none" : button.GetComponentInChildren<LocText>().text;

        private static void Mapping(Report r, MainMenu menu)
        {
            var buttons = DeckMainMenu.Buttons().ToList();
            r.Info("buttons: " + string.Join(" | ", buttons.Select(b => b.Key.name + "->" + Label(b.Value) + "[" + Handlers(b.Value) + "]")));
            r.Equal(9, buttons.Count, "card, two wide buttons, six tiles");
            if (buttons.Count < 9)
            {
                return;
            }
            r.Check(buttons[0].Value == menu.Button_ResumeGame && Handlers(buttons[0].Value).Contains("ResumeGame"), "card presses the game's Resume (MainMenu.ResumeGame)");
            r.Check(buttons[1].Value == menu.Button_NewGame && Handlers(buttons[1].Value).Contains("NewGame"), "New Game presses the game's (MainMenu.NewGame)");
            r.Check(Handlers(buttons[2].Value).Contains("LoadGame"), "Load Game presses the game's (MainMenu.LoadGame)");
            r.Equal((string)STRINGS.UI.FRONTEND.MAINMENU.RETIREDCOLONIES, Label(buttons[3].Value), "Summaries tile: the game's Colony Summaries button");
            r.Check(buttons[4].Value == menu.lockerButton, "Closet tile: the game's Supply Closet button");
            r.Check(Handlers(buttons[5].Value).Contains("Mods"), "Mods tile presses MainMenu.Mods");
            r.Check(Handlers(buttons[6].Value).Contains("Options"), "Options tile presses MainMenu.Options");
            r.Check(Handlers(buttons[7].Value).Contains("Translations"), "Language tile presses MainMenu.Translations");
            r.Check(Handlers(buttons[8].Value).Contains("QuitGame"), "Quit tile presses MainMenu.QuitGame");
        }

        private static void Lines(Report r)
        {
            var tiles = DeckMainMenu.Buttons().Skip(3).Select(b => b.Key).ToList();
            var titles = tiles.Select(t => DeckMainMenu.ScreenRect((RectTransform)t.Find("Title"))).ToList();
            float spread = titles.Max(t => t.yMin) - titles.Min(t => t.yMin);
            r.AtMost(0.5f, spread, "tile labels on one line (px)");
            var icons = tiles.Select(t => (RectTransform)(t.Find("Icon") ?? t.Find("Glyph"))).Select(DeckMainMenu.ScreenRect).ToList();
            r.AtMost(0.5f, icons.Max(i => i.height) - icons.Min(i => i.height), "tile icon boxes the same height (px)");
            r.AtMost(0.5f, icons.Max(i => i.yMin) - icons.Min(i => i.yMin), "tile icon boxes on one line (px)");
            var all = DeckMainMenu.Buttons().Select(b => DeckMainMenu.ScreenRect(b.Key)).ToList();
            r.Check(all.All(b => b.xMin >= 0f && b.yMin >= 0f && b.xMax <= Screen.width && b.yMax <= Screen.height), "every button on screen");
        }

        /// <summary>The Supply Closet's mark for unopened items shows on the tile when the game's button has it.</summary>
        private static IEnumerator Closet(Report r, MainMenu menu)
        {
            GameObject mark = menu.lockerButton.GetComponent<HierarchyReferences>().GetReference<RectTransform>("AttentionIcon").gameObject;
            Transform badge = DeckMainMenu.Buttons().First(b => b.Value == menu.lockerButton).Key.Find("Attention");
            if (!r.Require(badge != null, "Closet tile has the game's unopened-items mark"))
            {
                yield break;
            }
            bool was = mark.activeSelf;
            mark.SetActive(true);
            yield return Kit.Frames(2);
            r.Check(badge.gameObject.activeSelf, "unopened items: the mark shows on the tile");
            mark.SetActive(false);
            yield return Kit.Frames(2);
            r.Check(!badge.gameObject.activeSelf, "nothing unopened: no mark");
            mark.SetActive(was);
        }

        private static void News(Report r, MainMenu menu)
        {
            MotdBox[] boxes = { menu.motd.boxA, menu.motd.boxB, menu.motd.boxC };
            int withNews = boxes.Count(b => b.pageDatas != null);
            int shown = boxes.Count(b => b.gameObject.activeSelf);
            r.Info($"news tiles with news: {withNews}, shown: {shown}");
            r.Equal(withNews > 0 ? 1 : 0, shown, "one news tile at a time");
            var ours = DeckMainMenu.Buttons().Select(b => DeckMainMenu.ScreenRect(b.Key)).ToList();
            bool moono = System.Type.GetType("OniMoono.Host.BrutalCredit, OniMoono") != null;
            foreach (MotdBox box in boxes.Where(b => b.gameObject.activeInHierarchy))
            {
                Rect news = DeckMainMenu.ScreenRect((RectTransform)box.transform);
                // Moono's tile: right of a lone news tile, its size, 8 px at 1440 apart (BrutalCredit.OnGUI).
                Rect brutal = new Rect(news.xMax + 8f * Screen.height / 1440f, news.y, news.width, news.height);
                r.Info($"news {news}, BRUTAL {(moono ? brutal.ToString() : "none (not Moono)")}");
                r.Check(!ours.Any(o => o.Overlaps(news)), "news tile clear of our buttons");
                r.Check(news.xMin >= 0f && news.yMin >= 0f && news.xMax <= Screen.width, "news tile on screen");
                if (moono)
                {
                    r.Check(!ours.Any(o => o.Overlaps(brutal)), "BRUTAL tile clear of our buttons");
                    r.Check(brutal.xMax <= Screen.width + 0.5f, "BRUTAL tile on screen", brutal.xMax.ToString("F0"));
                }
            }
        }

        private static IEnumerator Focus(Report r, MainMenu menu)
        {
            r.Check(DeckMainMenu.FocusShown && DeckMainMenu.FocusedTarget == menu.Button_ResumeGame, "focus starts on the card");
            var b = DeckMainMenu.Buttons().Select(p => p.Value).ToList();
            yield return Tap(global::Action.ManageStarmap);
            r.Check(DeckMainMenu.FocusedTarget == b[1], "D-pad down: New Game", Label(DeckMainMenu.FocusedTarget));
            yield return Tap(global::Action.ManageResearch);
            r.Check(DeckMainMenu.FocusedTarget == b[2], "D-pad right: Load Game", Label(DeckMainMenu.FocusedTarget));
            yield return Tap(global::Action.ManageStarmap);
            r.Check(DeckMainMenu.FocusedTarget == b[7], "D-pad down from Load: the tile under it (Language)", Label(DeckMainMenu.FocusedTarget));
            yield return Tap(global::Action.ManagePriorities);
            r.Check(DeckMainMenu.FocusedTarget == b[6], "D-pad left: Options", Label(DeckMainMenu.FocusedTarget));
            yield return Tap(global::Action.ManageSkills);
            r.Check(DeckMainMenu.FocusedTarget == b[2], "D-pad up from Options: Load Game (nearest above)", Label(DeckMainMenu.FocusedTarget));
            yield return Tap(global::Action.ManageSkills);
            r.Check(DeckMainMenu.FocusedTarget == b[0], "D-pad up: the card", Label(DeckMainMenu.FocusedTarget));
            yield return Tap(global::Action.ManageSkills);
            r.Check(DeckMainMenu.FocusedTarget == b[0], "D-pad up at the top: stays", Label(DeckMainMenu.FocusedTarget));

            // A on Options: the game's Options screen opens; the D-pad is then the game's.
            yield return Tap(global::Action.ManageStarmap);
            yield return Tap(global::Action.ManageResearch);
            yield return Tap(global::Action.ManageStarmap);
            yield return Tap(global::Action.ManagePriorities);
            r.Check(DeckMainMenu.FocusedTarget == b[6], "back on Options");
            yield return Tap(global::Action.MouseLeft);
            yield return Kit.RealSeconds(0.3f);
            OptionsMenuScreen options = Object.FindObjectsByType<OptionsMenuScreen>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault();
            r.Check(options != null && options.isActiveAndEnabled, "A on the focused Options tile opens the game's Options");
            r.Check(!DeckMainMenu.OnButton(global::Action.ManageSkills, true), "Options open: the D-pad is not ours");
            r.Check(!DeckMainMenu.OnButton(global::Action.MouseLeft, true), "Options open: A is not ours");
            if (options != null)
            {
                options.Deactivate();
            }
            yield return Kit.RealSeconds(0.3f);
            r.Check(Object.FindObjectsByType<OptionsMenuScreen>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length == 0, "Options closed");

            // The stick hides the focus; A is a click again; the D-pad shows it where it was.
            DeckInput.StickOverride = new Vector2(0.8f, 0f);
            yield return Kit.Frames(3);
            DeckInput.StickOverride = Vector2.zero;
            yield return Kit.Frames(1);
            r.Check(!DeckMainMenu.FocusShown, "the stick hides the focus");
            r.Check(!DeckMainMenu.OnButton(global::Action.MouseLeft, true), "no focus: A goes to the game (a click)");
            DeckMainMenu.OnButton(global::Action.MouseLeft, false);
            yield return Tap(global::Action.ManageStarmap);
            r.Check(DeckMainMenu.FocusShown && DeckMainMenu.FocusedTarget == b[6], "D-pad shows the focus again where it was, without moving");
            DeckInput.StickOverride = null;
        }

        private static IEnumerator NoResume(Report r, MainMenu menu)
        {
            menu.Button_ResumeGame.gameObject.SetActive(false);
            DeckMainMenu.Refresh();
            yield return Kit.Frames(2);
            var buttons = DeckMainMenu.Buttons().ToList();
            r.Check(buttons[0].Value == menu.Button_NewGame, "no Resume: the card is New Game");
            r.Equal(8, buttons.Count, "no Resume: New Game not twice");
            r.Check(buttons.Count > 1 && Handlers(buttons[1].Value).Contains("LoadGame"), "no Resume: Load Game second");
            if (buttons.Count > 1)
            {
                r.Near(DeckMainMenu.ScreenRect(buttons[0].Key).width, DeckMainMenu.ScreenRect(buttons[1].Key).width, 1f, "no Resume: Load Game takes the whole row");
            }
            menu.RefreshResumeButton();
            yield return Kit.Frames(2);
            r.Check(DeckMainMenu.Buttons().First().Value == menu.Button_ResumeGame, "the game's refresh brings Resume back");
        }

        private static IEnumerator Off(Report r, MainMenu menu)
        {
            SetOpt("SteamDeckMainMenu=false", null);
            yield return Kit.Frames(3);
            Given(r, menu, "option off");
            SetOpt("SteamDeckMainMenu=true", null);
            yield return Kit.Frames(3);
            r.Check(DeckMainMenu.Shown, "option on again: ours again");
            SteamDeck.ForceDeck(false);
            yield return Kit.Frames(3);
            Given(r, menu, "not a Deck (mouse PC)");
            SteamDeck.ForceDeck(true);
            yield return Kit.Frames(3);
            r.Check(DeckMainMenu.Shown, "a Deck again: ours again");
            SetOpt("SteamDeck=false", null);
            yield return Kit.Frames(3);
            Given(r, menu, "feature off");
        }

        private static void Given(Report r, MainMenu menu, string when)
        {
            r.Check(!DeckMainMenu.Shown && GameObject.Find("GravitasDeckMenu") == null, when + ": ours is gone");
            r.Check(menu.buttonParent.GetComponent<CanvasGroup>() == null, when + ": the game's column is back as it was");
            r.Check(menu.logoGroup.activeSelf, when + ": DLC banners back");
            MotdBox[] boxes = { menu.motd.boxA, menu.motd.boxB, menu.motd.boxC };
            r.Check(boxes.All(b => b.gameObject.activeSelf == (b.pageDatas != null)), when + ": every news tile with news shown");
            var layout = menu.motd.boxA.transform.parent.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            r.Equal(0, layout.padding.right, when + ": news row's padding back");
            r.Equal(1f, menu.motd.boxA.transform.parent.localScale.x, when + ": news row's scale back");
        }

        private static bool PrepareVirtualCursor()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            UnityEngine.EventSystems.VirtualInputModule module = events != null ? events.GetComponent<UnityEngine.EventSystems.VirtualInputModule>() : null;
            GameObject cursor = GameObject.Find("VirtualCursor");
            if (module == null || cursor == null)
            {
                return false;
            }
            module.m_VirtualCursor = cursor.GetComponent<RectTransform>();
            return module.m_VirtualCursor != null;
        }

        private static IEnumerator Press(global::Action action, bool down)
        {
            KInputManager.currentControllerIsGamepad = true;
            bool disabled = KScreenManager.inputDisabled;
            KScreenManager.inputDisabled = false;
            try
            {
                pad.QueueControllerEvent(action, down);
                pad.Dispatch();
            }
            finally
            {
                KScreenManager.inputDisabled = disabled;
            }
            yield return Kit.Frames(2);
        }

        private static IEnumerator Tap(global::Action action)
        {
            yield return Press(action, true);
            yield return Press(action, false);
        }
    }
}
