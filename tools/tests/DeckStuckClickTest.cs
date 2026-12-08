// GravitasToolkit SteamDeck, a stuck click of the game's virtual cursor (DeckInput). Start on the main menu: -MainMenu.
// The cursor takes a press of A only after it saw the previous release, and a drag stops its clicks until its release;
// a release it never saw left every button unclickable until the touch screen was used. With A up for a moment, the
// feature tells the cursor A is up; with A held it leaves the press alone.
// arg: unused.
using System.Collections;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using UnityEngine;
using VirtualInputModule = UnityEngine.EventSystems.VirtualInputModule;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckStuckClickTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DeckStuckClick", output);
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            VirtualInputModule cursor = events != null ? events.GetComponent<VirtualInputModule>() : null;
            KInputController pad = Global.GetInputManager()?.GetController(0);
            if (!r.Require(MainMenu.Instance != null, "on the main menu") || !r.Require(cursor != null, "the game's virtual cursor")
                || !r.Require(pad != null, "a controller"))
            {
                r.Summary();
                yield break;
            }
            SetOpt("SteamDeck=true", output);
            SteamDeck.ForceDeck(true);
            yield return Kit.Frames(2);

            DeckInput.Filter(pad, global::Action.MouseLeft, true);
            Stick(cursor);
            yield return Kit.RealSeconds(0.4f);
            r.Check(cursor.conButtonStates.affirmativeDown, "A held: the cursor keeps its press");

            DeckInput.Filter(pad, global::Action.MouseLeft, false);
            Stick(cursor);
            DeckInput.Tick();
            r.Check(cursor.conButtonStates.affirmativeDown, "just released: not touched yet (the release may be on its way)");
            yield return Kit.RealSeconds(0.4f);
            r.Check(!cursor.conButtonStates.affirmativeDown, "A up a moment, the release lost: the cursor is told A is up");
            r.Check(!cursor.mouseMovementOnly, "a drag left behind no longer stops the cursor's clicks");

            SteamDeck.ForceDeck(null);
            SetOpt("SteamDeck=false", null);
            yield return Kit.Frames(2);
            Stick(cursor);
            yield return Kit.RealSeconds(0.4f);
            r.Check(cursor.conButtonStates.affirmativeDown, "feature off: nothing touched");
            cursor.conButtonStates.affirmativeDown = false;
            cursor.mouseMovementOnly = false;
            r.Summary();
        }

        /// <summary>The state a press leaves when its release never reaches the cursor.</summary>
        private static void Stick(VirtualInputModule cursor)
        {
            cursor.conButtonStates.affirmativeDown = true;
            cursor.mouseMovementOnly = true;
        }
    }
}
