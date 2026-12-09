// GravitasToolkit SteamDeck, the Deck's buttons in the mod's own windows (DeckWindows). Start on the main menu: -MainMenu.
// The machine is treated as a Steam Deck (SteamDeck.ForceDeck); buttons go to DeckWindows.OnButton as the feature's
// controller filter sends them. In the New colony window: B steps back (picker, card) and does nothing at the top,
// held it closes the window; R1 / L1 on a card keep it and open the next / previous asteroid's, over a slider they
// step it; Y rerolls, X undoes; the D-pad walks only controls a click would reach (inside an open card, not behind it),
// starts on the first control when the cursor is elsewhere, and shows the tooltip of the control it lands on.
// arg: unused.
using System.Collections;
using System.Text;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Features.SteamDeck;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckWindowsTest
    {
        private static NcWindow Win => NcWindow.Current;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DeckWindows", output);
            if (!r.Require(MainMenu.Instance != null, "on the main menu") || !r.Require(NewColonyFeature.Service != null, "New colony on"))
            {
                r.Summary();
                yield break;
            }
            SetOpt("SteamDeck=true", output);
            SteamDeck.ForceDeck(true);
            if (!r.Require(PrepareVirtualCursor(), "the game's virtual cursor found"))
            {
                Restore();
                r.Summary();
                yield break;
            }
            Win?.Close();
            yield return Kit.Frames(2);
            ColonyService s = NewColonyFeature.Service;
            GravitasToolkit.Features.NewColony.Ui.NcWindow.Show(s, s.CreateFromCurrentSettings());
            yield return Kit.Frames(5);
            if (r.Require(Win != null, "window open"))
            {
                r.Check(DeckWindows.Top() == (IDeckWindow)Win, "the window is the Deck's top window");
                yield return Back(r);
                yield return Bumpers(r);
                yield return Shortcuts(r);
                yield return Walk(r);
                yield return HoldB(r);
            }
            Win?.Close();
            Restore();
            r.Summary();
        }

        private static IEnumerator Back(Report r)
        {
            Tap(global::Action.MouseRight);
            yield return null;
            r.Check(Win != null && Win.IsActive(), "B at the top: the window stays");
            int start = Win.Setup.StartIndex;
            Win.OpenAsteroid(start);
            yield return null;
            Win.Cards.OpenPicker("geysers");
            yield return null;
            Tap(global::Action.MouseRight);
            yield return null;
            r.Equal("card", Win.Cards.View, "B in a picker: back to the card");
            Tap(global::Action.MouseRight);
            yield return null;
            r.Check(!Win.Modal.IsOpen, "B on the card: the card closes");
            r.Check(Win.IsActive(), "the window stays");
        }

        private static IEnumerator Bumpers(Report r)
        {
            if (Win.Setup.Asteroids.Count < 2)
            {
                r.Info("one asteroid: bumpers skipped");
                yield break;
            }
            Win.OpenAsteroid(0);
            yield return null;
            Tap(global::Action.ZoomIn);
            yield return null;
            r.Check(Win.Modal.IsOpen && Win.Cards.BrowsesAsteroid && Win.Cards.Index == 1, "R1 on a card: the next asteroid's card (" + Win.Cards.Index + ")");
            Tap(global::Action.ZoomOut);
            Tap(global::Action.ZoomOut);
            yield return null;
            r.Equal(Win.Setup.Asteroids.Count - 1, Win.Cards.Index, "L1 twice: wraps to the last asteroid");
            Win.Cards.OpenPicker("size");
            yield return Kit.Frames(2);
            UiSlider size = Win.Cards.SizeSlider;
            if (r.Require(size != null, "size slider"))
            {
                size.Drag(2);
                DeckCursor.MoveTo(DeckCursor.ScreenCentre((RectTransform)size.transform));
                yield return Kit.Frames(2);
                Tap(global::Action.ZoomIn);
                r.Equal(3, size.Value, "R1 over a slider steps it");
                Tap(global::Action.ZoomOut);
                r.Equal(2, size.Value, "L1 steps it back");
                r.Equal("size", Win.Cards.View, "the picker stays");
            }
            // Northern lights: the whole row is the switch's target, not only its small pill.
            Win.Cards.Back();
            Win.Cards.OpenPicker("light");
            yield return Kit.Frames(2);
            UiSwitch lights = Win.Cards.LightSwitch;
            if (r.Require(lights != null, "northern lights switch"))
            {
                bool was = lights.On;
                RectTransform pill = (RectTransform)lights.transform;
                Vector2 label = DeckCursor.ScreenCentre(pill) + new Vector2(-pill.rect.width * pill.lossyScale.x * 4f, 0f);
                GameObject hit = DeckPanel.HitAt(label);
                UiPointer row = hit != null ? hit.GetComponentInParent<UiPointer>() : null;
                r.Check(row != null && row.name == "NorthernLightsRow", "the label beside the switch is its click target (" + (hit != null ? hit.name : "nothing") + ")");
                row?.Clicked?.Invoke();
                r.Check(lights.On != was, "a click on the row switches it");
            }
            Win.Cards.Cancel();
            yield return null;
        }

        private static IEnumerator Shortcuts(Report r)
        {
            ColonyService s = NewColonyFeature.Service;
            while (Win.History.CanUndo)
            {
                Win.Undo();
            }
            string before = s.ToCode(Win.Setup);
            Tap(global::Action.Dig);
            r.Equal(before, s.ToCode(Win.Setup), "X with nothing to undo: no change");
            if (Win.RerollButton.Disabled)
            {
                r.Info("fixed seed: Y skipped");
                yield break;
            }
            Tap(global::Action.BuildingCancel);
            yield return null;
            r.Check(s.ToCode(Win.Setup) != before, "Y rerolls");
            Tap(global::Action.Dig);
            yield return null;
            r.Equal(before, s.ToCode(Win.Setup), "X undoes it");
            Win.OpenAsteroid(Win.Setup.StartIndex);
            yield return null;
            string inCard = s.ToCode(Win.Setup);
            Tap(global::Action.BuildingCancel);
            r.Equal(inCard, s.ToCode(Win.Setup), "Y with a card open: no reroll");
            Win.Cards.Cancel();
            yield return null;
        }

        private static IEnumerator Walk(Report r)
        {
            DeckCursor.MoveTo(DeckCursor.ScreenCentre(Win.UndoButton.GetComponent<RectTransform>()));
            yield return Kit.Frames(2);
            Vector2 from = Cursor();
            Tap(global::Action.ManageResearch);
            yield return Kit.Frames(2);
            r.Check((Cursor() - from).x > 1f, "D-pad right moves the cursor right (" + from + " to " + Cursor() + ")");
            Win.OpenAsteroid(Win.Setup.StartIndex);
            yield return Kit.Frames(2);
            RectTransform card = (RectTransform)Win.Modal.transform;
            int inside = 0, steps = 0;
            foreach (global::Action dir in new[] { global::Action.ManageStarmap, global::Action.ManageStarmap, global::Action.ManageResearch, global::Action.ManageStarmap, global::Action.ManageSkills, global::Action.ManagePriorities })
            {
                Tap(dir);
                yield return Kit.Frames(1);
                GameObject hit = DeckPanel.HitAtCursor();
                steps++;
                if (hit != null && hit.transform.IsChildOf(card))
                {
                    inside++;
                }
            }
            r.Equal(steps, inside, "with a card open the D-pad stays on the card's controls");
            Win.Cards.Cancel();
            yield return null;

            // The starting-asteroid picker: from outside the window the first press lands on the first tile, and the
            // tile the D-pad lands on shows its tooltip (what the cluster is).
            Win.Cards.OpenStartPicker();
            yield return Kit.Frames(3);
            DeckCursor.MoveTo(new Vector2(2f, 2f));
            yield return Kit.Frames(2);
            Tap(global::Action.ManageStarmap);
            yield return Kit.Frames(2);
            GameObject first = DeckPanel.HitAtCursor();
            r.Check(first != null && first.transform.IsChildOf(Win.Modal.transform), "cursor outside: the first D-pad press lands in the picker");
            Tap(global::Action.ManageResearch);
            yield return Kit.Frames(2);
            ToolTip tip = DeckWindows.ShownTip;
            r.Check(tip != null && tip.multiStringCount > 0 && !string.IsNullOrEmpty(tip.GetMultiString(0)), "the tile it lands on shows its tooltip (" + (tip != null && tip.multiStringCount > 0 ? tip.GetMultiString(0).Replace("\n", " / ") : "none") + ")");
            DeckCursor.MoveTo(new Vector2(2f, 2f));
            yield return Kit.Frames(1);
            Gamepad();
            DeckWindows.Tick();
            r.Check(DeckWindows.ShownTip == null, "the cursor moved away: the tooltip goes");
            Win.Cards.Cancel();
            yield return null;
        }

        private static IEnumerator HoldB(Report r)
        {
            Gamepad();
            DeckWindows.OnButton(global::Action.MouseRight, true);
            float end = Time.unscaledTime + 0.8f;
            while (Time.unscaledTime < end)
            {
                Gamepad();
                DeckWindows.Tick();
                yield return null;
            }
            bool swallowed = DeckWindows.OnButton(global::Action.MouseRight, false);
            yield return Kit.Frames(2);
            r.Check(Win == null || !Win.IsActive(), "B held closes the window");
            r.Check(swallowed, "the release is swallowed");
        }

        private static void Tap(global::Action action)
        {
            Gamepad();
            DeckWindows.OnButton(action, true);
            DeckWindows.OnButton(action, false);
        }

        private static void Gamepad()
        {
            // Without a real controller the game leaves gamepad mode every frame.
            KInputManager.currentControllerIsGamepad = true;
        }

        private static Vector2 Cursor()
        {
            return new Vector2(KInputManager.virtualCursorPos.x, KInputManager.virtualCursorPos.y);
        }

        private static void Restore()
        {
            DeckWindows.Forget();
            SteamDeck.ForceDeck(null);
            KInputManager.currentControllerIsGamepad = false;
            SetOpt("SteamDeck=false", null);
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
    }
}
