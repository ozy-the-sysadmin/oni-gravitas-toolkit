// GravitasToolkit SteamDeck, a mod's notice over the Deck main menu (DeckMainMenu). Start on the main menu: -MainMenu.
// Other mods show notices at start with PLib's dialog, which the game does not count as modal: the Deck main menu must
// still step aside, so A and the D-pad reach the dialog and not the menu's focused button, the focus frame goes, and the
// dialog's buttons are what the cursor hits.
// arg: unused.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using PeterHan.PLib.UI;
using UnityEngine;
using static OniTests.TestLab;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class DeckMenuDialogTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DeckMenuDialog", output);
            if (!r.Require(MainMenu.Instance != null, "on the main menu"))
            {
                r.Summary();
                yield break;
            }
            SetOpt("SteamDeck=true", output);
            SteamDeck.ForceDeck(true);
            yield return Kit.Frames(5);
            KScreen dialog = null;
            if (r.Require(DeckMainMenu.Shown, "the Deck main menu is shown"))
            {
                DeckMainMenu.OnButton(global::Action.ManageSkills, true);
                DeckMainMenu.OnButton(global::Action.ManageSkills, false);
                r.Check(DeckMainMenu.FocusShown, "D-pad: the menu's focus frame shows");

                bool closed = false;
                GameObject built = new PDialog("ModNotice")
                {
                    Title = "Mod updated",
                    DialogClosed = _ => closed = true,
                }.AddButton("ok", "OK", null, null, null).Build();
                dialog = built.GetComponent<KScreen>();
                dialog.Activate();
                yield return Kit.Frames(3);

                r.Check(!DeckMainMenu.FocusShown, "a notice over the menu: the focus frame goes");
                r.Check(!DeckMainMenu.OnButton(global::Action.MouseLeft, true), "A is not taken by the menu");
                DeckMainMenu.OnButton(global::Action.MouseLeft, false);
                r.Check(!DeckMainMenu.OnButton(global::Action.ManageSkills, true), "the D-pad is not taken by the menu");
                DeckMainMenu.OnButton(global::Action.ManageSkills, false);
                r.Check(!closed, "the notice is still open");

                KButton ok = null;
                foreach (KButton b in built.GetComponentsInChildren<KButton>())
                {
                    ok = b;
                }
                if (r.Require(ok != null, "the notice's OK button"))
                {
                    GameObject hit = HitAt(DeckMainMenu.ScreenRect((RectTransform)ok.transform).center);
                    r.Check(hit != null && hit.transform.IsChildOf(built.transform), "the cursor over OK hits the notice",
                        hit != null ? hit.name : "nothing");
                }
            }
            if (dialog != null && dialog.isActiveAndEnabled)
            {
                dialog.Deactivate();
            }
            SteamDeck.ForceDeck(null);
            SetOpt("SteamDeck=false", null);
            r.Summary();
        }

        private static GameObject HitAt(Vector2 screen)
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null)
            {
                return null;
            }
            List<RaycastResult> hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = screen }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }
    }
}
