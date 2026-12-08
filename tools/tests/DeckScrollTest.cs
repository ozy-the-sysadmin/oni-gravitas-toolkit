// GravitasToolkit SteamDeck, right stick scrolling (DeckScroll). Start on the main menu: -MainMenu.
// The machine is treated as a Steam Deck (SteamDeck.ForceDeck) and the camera stick is the test's own
// (DeckInput.CameraStickOverride). In the New colony window, with the cursor over a list longer than it shows: pushing
// the stick down scrolls it down, up scrolls it back to the top and stops there, a released stick stops; with the
// cursor elsewhere or the feature off, nothing scrolls.
// arg: unused.
using System.Collections;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Features.SteamDeck;
using OniKit.Ui;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckScrollTest
    {
        /// <summary>The last push scrolled on some frame.</summary>
        private static bool scrolled;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DeckScroll", output);
            if (!r.Require(MainMenu.Instance != null, "on the main menu") || !r.Require(NewColonyFeature.Service != null, "New colony on"))
            {
                r.Summary();
                yield break;
            }
            SetOpt("SteamDeck=true", output);
            SteamDeck.ForceDeck(true);
            KInputManager.currentControllerIsGamepad = true;
            if (!r.Require(PrepareVirtualCursor(), "the game's virtual cursor found"))
            {
                Restore();
                r.Summary();
                yield break;
            }
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            IColonySetupService s = NewColonyFeature.Service;
            NewColonyFeature.Window.Open(s, s.CreateFromCurrentSettings());
            yield return Kit.Frames(5);
            NcWindow win = NcWindow.Current;
            if (!r.Require(win != null, "window open"))
            {
                Restore();
                r.Summary();
                yield break;
            }
            win.OpenAsteroid(win.Setup.StartIndex);
            yield return null;
            UiScroll list = null;
            win.Cards.OpenPicker("geysers");
            foreach (GeyserTypeInfo geyser in s.GeyserTypes(win.Cards.Draft).Where(g => g.Unavailable == null).Take(10))
            {
                win.Cards.AddGeyser(geyser.Id);
            }
            foreach (string picker in new[] { "geysers", "traits", "landmarks" })
            {
                if (win.Cards.View != picker)
                {
                    win.Cards.OpenPicker(picker);
                }
                yield return Kit.Frames(3);
                list = Object.FindObjectsOfType<UiScroll>().FirstOrDefault(u => u.isActiveAndEnabled && u.Overflowing);
                if (list != null)
                {
                    r.Info("list: " + picker + " picker, view " + list.ViewHeight.ToString("0") + ", content " + list.ContentHeight.ToString("0"));
                    break;
                }
                win.Cards.Back();
                yield return null;
            }
            if (r.Require(list != null, "a list longer than it shows"))
            {
                yield return Scrolls(r, list);
            }
            win.Close();
            Restore();
            r.Summary();
        }

        private static IEnumerator Scrolls(Report r, UiScroll list)
        {
            RectTransform view = list.Viewport;
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(null, view.TransformPoint(view.rect.center));
            list.SetOffset(0f);
            DeckCursor.MoveTo(centre);
            yield return Push(new Vector2(0f, -1f), 0.4f);
            if (!r.Check(scrolled, "the stick scrolls the list under the cursor"))
            {
                var events = UnityEngine.EventSystems.EventSystem.current;
                var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = centre }, hits);
                r.Info("engaged " + SteamDeck.Engaged + ", walking " + DeckPanel.Walking + ", holds cursor " + DeckInput.HoldsCursor
                    + ", cursor " + KInputManager.virtualCursorPos.x + "," + KInputManager.virtualCursorPos.y + ", centre " + centre
                    + ", hits " + string.Join(" | ", hits.Take(4).Select(h => h.gameObject.name + "<" + (h.gameObject.transform.parent != null ? h.gameObject.transform.parent.name : ""))));
            }
            float down = list.Offset;
            r.Check(down > 20f, "down scrolls down (offset " + down.ToString("0") + ")");
            yield return Push(new Vector2(0f, 0.3f), 0.2f);
            r.Check(list.Offset < down && list.Offset > down - 60f, "a light push scrolls slowly (" + down.ToString("0") + " to " + list.Offset.ToString("0") + ")");
            yield return Push(new Vector2(0f, 1f), 2f);
            r.Equal(0f, list.Offset, "up scrolls back and stops at the top");
            yield return Push(Vector2.zero, 0.1f);
            r.Check(!scrolled, "released, nothing scrolls");

            DeckCursor.MoveTo(new Vector2(4f, 4f));
            yield return Push(new Vector2(0f, -1f), 0.3f);
            r.Check(!scrolled && list.Offset == 0f, "cursor away from the list: no scroll");

            DeckCursor.MoveTo(centre);
            SetOpt("SteamDeck=false", null);
            yield return Push(new Vector2(0f, -1f), 0.3f);
            r.Check(!scrolled && list.Offset == 0f, "feature off: no scroll");
            SetOpt("SteamDeck=true", null);
        }

        private static IEnumerator Push(Vector2 stick, float seconds)
        {
            DeckInput.CameraStickOverride = stick;
            float end = Time.unscaledTime + seconds;
            scrolled = false;
            while (Time.unscaledTime < end)
            {
                // Without a real controller the game leaves gamepad mode every frame: set it, then tick as the feature does.
                KInputManager.currentControllerIsGamepad = true;
                DeckScroll.Tick();
                scrolled |= DeckScroll.Scrolling;
                yield return null;
            }
        }

        private static void Restore()
        {
            DeckInput.CameraStickOverride = null;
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
