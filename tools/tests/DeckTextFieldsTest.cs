// GravitasToolkit SteamDeck, Steam's keyboard for the mod's text fields (DeckTextFields). Start on the main menu: -MainMenu.
// The game's own fields open Steam's on-screen keyboard when they get focus; PLib's plain fields, which every window of
// the mod uses, did not. In the New colony window's "save preset" dialog, the name field gets focus as a click gives
// it: the keyboard is asked for once, Enter puts its text in the field and the field lets go; closing it keeps the
// text. With the feature off nothing is asked. The real keyboard is replaced (DeckTextFields.ShowOverride).
// arg: unused.
using System;
using System.Collections;
using System.Text;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Features.SteamDeck;
using TMPro;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DeckTextFieldsTest
    {
        private static NcWindow Win => NcWindow.Current;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DeckTextFields", output);
            if (!r.Require(MainMenu.Instance != null, "on the main menu") || !r.Require(NewColonyFeature.Service != null, "New colony on"))
            {
                r.Summary();
                yield break;
            }
            SetOpt("SteamDeck=true", output);
            SteamDeck.ForceDeck(true);
            int asks = 0;
            string shownText = null;
            Action<SteamGamepadTextInputData> done = null;
            DeckTextFields.ShowOverride = (description, text, callback) =>
            {
                asks++;
                shownText = text;
                done = callback;
            };
            Win?.Close();
            yield return Kit.Frames(2);
            ColonyService s = NewColonyFeature.Service;
            GravitasToolkit.Features.NewColony.Ui.NcWindow.Show(s, s.CreateFromCurrentSettings());
            yield return Kit.Frames(5);
            if (r.Require(Win != null, "window open"))
            {
                Win.Presets.ShowSave();
                yield return Kit.Frames(2);
                TMP_InputField field = Win.Modal.Body.GetComponentInChildren<TMP_InputField>();
                if (r.Require(field != null, "the save dialog's name field"))
                {
                    yield return Focus(field);
                    r.Equal(1, asks, "the field gets focus: the keyboard is asked for");
                    r.Equal("", shownText, "with the field's text");
                    yield return Kit.Frames(3);
                    r.Equal(1, asks, "asked once while the field keeps focus");

                    done?.Invoke(new SteamGamepadTextInputData { submitted = true, input = "Deck base" });
                    yield return null;
                    r.Equal("Deck base", field.text, "Enter: the typed text is in the field");
                    r.Check(!field.isFocused, "the field lets go of focus");

                    yield return Focus(field);
                    r.Equal(2, asks, "focus again: asked again");
                    done?.Invoke(new SteamGamepadTextInputData { submitted = false, input = "" });
                    yield return null;
                    r.Equal("Deck base", field.text, "keyboard closed: the text stays");

                    SetOpt("SteamDeck=false", null);
                    yield return Focus(field);
                    r.Equal(2, asks, "feature off: no keyboard");
                    field.DeactivateInputField();
                }
            }
            Win?.Close();
            DeckTextFields.ShowOverride = null;
            SteamDeck.ForceDeck(null);
            SetOpt("SteamDeck=false", null);
            r.Summary();
        }

        /// <summary>What a click on the field does: selects it and gives it focus.</summary>
        private static IEnumerator Focus(TMP_InputField field)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
            yield return Kit.Frames(3);
        }
    }
}

