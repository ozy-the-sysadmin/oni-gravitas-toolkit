// Duplicant customiser, stage B (the interface). Drives every control through the window's own methods (the same code
// paths as the clicks) and asserts the session after each; screenshots of every state are written in-process to
// <Kit.StateDir>\dupeshots\<prefix>_<name>.png (ScreenCapture.CaptureScreenshot, by reflection, as NewColonyUiTest).
// Run on the colony-start screen ("Choose three Duplicants") for the start steps, in a loaded colony for "pod".
// Nothing is committed to a card except by "commit" (which resets the card's Duplicant to its roll again).
// arg: ';'-separated steps (default "all" = the colony-start run; "podall" = the Printing Pod run):
//   options          editing at colony start and the pod, points and care-package choice on (not saved)
//   scale:<f>        sets the game's UI scale (every KCanvasScaler.SetUserScale, as the options screen does; not saved)
//   cards            gear in place of the pencil, underline as wide as the name, no points chip on unedited cards
//   rename:<i>       click-to-rename on card i: keep, Esc, empty refused
//   open:<i>         opens the editor on card i
//   toolbar          undo / redo, the points stepper, typing the total, the "?" ledger (hover, pin, close)
//   interests        − / +, typing a level, the interest chooser (pills, 6 interests, two columns, Back reverts)
//   traits           the trait chooser: tiles, pills, tabs, filter (both tabs), sorts, up to 8 traits, OK keeps
//   popovers         outfit grid, stress / overjoyed lists: open, toggle on re-click, pick
//   escape           Esc closes popover, filter, chooser, then the window
//   cancel           an edit then Cancel: the card is unchanged
//   commit           an edit then OK: the card shows it (points chip when points changed); Reset brings the roll back
//   bionic           a Bionic Duplicant (Bionic Booster Pack): Bionic systems, booster and bug choosers
//   pod              opens the Printing Pod screen (needs a Telepad)
//   cp               the care-package chooser: list = eligible, filter, pick replaces, ✕ leaves it
//   shots[:<prefix>] screenshots of every state at the current scale
//   close            closes the editor and the chooser if open
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features;
using GravitasToolkit.Features.DupeGeneration;
using GravitasToolkit.Features.DupeGeneration.Ui;
using UnityEngine;

namespace ToolkitTests
{
    public static class DupeUiTest
    {
        private static DupeEditor Ed => DupeEditor.Current;

        private static IDupeSession S => Ed.Session;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DupeUi " + arg, output);
            if (string.IsNullOrEmpty(arg) || arg == "all")
            {
                arg = "options;cards;rename:0;open:0;toolbar;interests;traits;popovers;escape;cancel;commit;bionic;shots:s100;"
                    + "scale:1.35;cards;open:0;shots:s135;close;scale:1";
            }
            else if (arg == "podall")
            {
                arg = "options;pod;cards;open:0;toolbar;traits;popovers;close;cp;shots:p100;scale:1.35;shots:p135;close;scale:1";
            }
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0)
                {
                    continue;
                }
                r.Info("> " + step);
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                IEnumerator body = null;
                try
                {
                    switch (name)
                    {
                        case "options": body = SetOptions(r); break;
                        case "scale": body = Scale(r, rest); break;
                        case "cards": body = Cards(r); break;
                        case "rename": body = Rename(r, int.Parse(rest)); break;
                        case "renameesc": body = RenameEscape(r, int.Parse(rest)); break;
                        case "pointsoff": body = PointsOff(r); break;
                        case "editoff": body = EditOff(r); break;
                        case "open": body = Open(r, int.Parse(rest)); break;
                        case "toolbar": body = Toolbar(r); break;
                        case "interests": body = Interests(r); break;
                        case "traits": body = Traits(r); break;
                        case "popovers": body = Popovers(r); break;
                        case "escape": body = Escape(r); break;
                        case "cancel": body = CancelStep(r); break;
                        case "commit": body = Commit(r); break;
                        case "bionic": body = Bionic(r); break;
                        case "pod": body = Pod(r); break;
                        case "cp": body = CarePackages(r); break;
                        case "shots": body = Shots(r, rest.Length > 0 ? rest : "s"); break;
                        case "close": body = Close(r); break;
                        default: r.Check(false, "unknown step " + step); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                if (body != null)
                {
                    yield return Guard(body, r, step);
                }
            }
            r.Summary();
        }

        private static IEnumerator Guard(IEnumerator body, Report r, string step)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext())
                    {
                        yield break;
                    }
                    current = body.Current;
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                    yield break;
                }
                yield return current;
            }
        }

        // ------------------------------------------------------------------------------------------------ helpers

        private static List<CharacterContainer> CardsShown() =>
            CharacterContainer.containers == null ? new List<CharacterContainer>()
                : CharacterContainer.containers.Where(c => c != null && c.stats != null && c.isActiveAndEnabled).ToList();

        private static CharacterContainer CardAt(int i)
        {
            List<CharacterContainer> cards = CardsShown();
            return i >= 0 && i < cards.Count ? cards[i] : null;
        }

        private static IEnumerator Shot(Report r, string name)
        {
            yield return Kit.Frames(4);
            string dir = Path.Combine(Kit.StateDir, "dupeshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            Type type = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            MethodInfo capture = type?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
            if (!r.Check(capture != null, "ScreenCapture.CaptureScreenshot found"))
            {
                yield break;
            }
            capture.Invoke(null, new object[] { path });
            yield return Kit.Frames(3);
            r.Info("shot " + path);
        }

        private static string Pill(int leftChange) => DupeText.PillText(leftChange);

        // ------------------------------------------------------------------------------------------------ steps

        private static IEnumerator SetOptions(Report r)
        {
            GravitasToolkit.Core.Options o = GravitasToolkit.Core.Options.Instance;
            o.DupeGeneration = DupeEditingMode.ColonyStartAndPod;
            o.DupeGenerationPoints = true;
            o.DupeGenerationCarePackages = true;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            foreach (CharacterContainer c in CardsShown())
            {
                c.SetInfoText();
            }
            yield return Kit.Frames(3);
            r.Check(DupeCustomiser.Ui is DupeCardUi, "the built-in interface is registered");
        }

        private static IEnumerator Scale(Report r, string value)
        {
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>())
            {
                s.SetUserScale(float.Parse(value, System.Globalization.CultureInfo.InvariantCulture));
            }
            yield return Kit.Frames(6);
            r.Info("UI scale " + value);
        }

        private static IEnumerator Cards(Report r)
        {
            yield return Kit.Frames(2);
            List<CharacterContainer> cards = CardsShown();
            if (!r.Require(cards.Count > 0, "selection cards shown"))
            {
                yield break;
            }
            foreach (CharacterContainer c in cards)
            {
                bool editable = DupeCustomiser.CanEdit(c);
                DupeCardDecor decor = c.GetComponent<DupeCardDecor>();
                string who = c.stats.Name;
                if (!editable)
                {
                    r.Check(decor == null || decor.Gear == null || !decor.Gear.gameObject.activeSelf, who + ": no gear where editing is off");
                    continue;
                }
                if (!r.Check(decor != null, who + ": card decorated"))
                {
                    continue;
                }
                r.Check(decor.Gear != null && decor.Gear.gameObject.activeInHierarchy, who + ": gear shown");
                KButton pencil = c.characterNameTitle.editNameButton;
                r.Check(pencil == null || !pencil.gameObject.activeSelf, who + ": game's pencil hidden");
                if (decor.Underline != null && decor.TitleText != null)
                {
                    decor.TitleText.ForceMeshUpdate();
                    float text = decor.TitleText.textBounds.size.x * decor.TitleText.rectTransform.lossyScale.x;
                    float line = decor.Underline.rectTransform.rect.width * decor.Underline.rectTransform.lossyScale.x;
                    r.Check(Mathf.Abs(text - line) <= 2.5f, who + ": underline as wide as the name", "text " + text.ToString("F1") + " line " + line.ToString("F1"));
                    r.Check(decor.Underline.gameObject.activeInHierarchy, who + ": underline shown");
                }
                bool changed = DupeCustomiser.PointsChanged(c.stats, out int budget, out int rolled);
                r.Check(decor.Chip == null || decor.Chip.gameObject.activeSelf == changed, who + ": points chip only when points changed", "changed " + changed);
            }
        }

        private static IEnumerator Rename(Report r, int index)
        {
            CharacterContainer c = CardAt(index);
            DupeCardDecor decor = c != null ? c.GetComponent<DupeCardDecor>() : null;
            if (!r.Require(decor != null && decor.RenameField != null, "card " + index + " has the rename control"))
            {
                yield break;
            }
            string original = c.stats.Name;
            decor.BeginRename();
            yield return Kit.Frames(2);
            r.Check(decor.Editing && decor.RenameField.gameObject.activeSelf && !decor.TitleText.gameObject.activeSelf, "click on the name: field in place of the title");
            decor.RenameField.text = "Testname";
            decor.FinishRename(true);
            yield return Kit.Frames(2);
            r.Equal("Testname", c.stats.Name, "Enter / click away keeps the name");
            r.Check(c.stats.personality.Name != "Testname", "the personality resource keeps its name");
            r.Equal("Testname", decor.TitleText.text, "the card shows it");
            decor.BeginRename();
            decor.RenameField.text = "Other";
            decor.FinishRename(false);
            yield return Kit.Frames(2);
            r.Equal("Testname", c.stats.Name, "Esc reverts");
            decor.BeginRename();
            decor.RenameField.text = "   ";
            decor.FinishRename(true);
            yield return Kit.Frames(2);
            r.Equal("Testname", c.stats.Name, "empty is refused");
            DupeCustomiser.Rename(c, original);
            yield return Kit.Frames(2);
            r.Equal(original, c.stats.Name, "name restored");
        }

        /// <summary>A real Escape key (virtual input through KInputManager) while renaming on a card: the edit ends, the screen stays.</summary>
        private static IEnumerator RenameEscape(Report r, int index)
        {
            CharacterContainer c = CardAt(index);
            DupeCardDecor decor = c != null ? c.GetComponent<DupeCardDecor>() : null;
            if (!r.Require(decor != null && decor.RenameField != null, "card " + index + " has the rename control"))
            {
                yield break;
            }
            KScreen screen = (KScreen)UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() ?? ImmigrantScreen.instance;
            string original = c.stats.Name;
            decor.BeginRename();
            yield return Kit.Frames(3);
            decor.RenameField.text = "Escaped";
            yield return Kit.PressKey("Escape");
            yield return Kit.Frames(5);
            r.Check(screen != null && screen.isActiveAndEnabled && CardsShown().Contains(c), "Esc while renaming: the screen stays");
            r.Check(!decor.Editing, "the edit ended");
            r.Equal(original, c.stats.Name, "and reverted the name");
        }

        /// <summary>"Change points" option off: the total is plain text (not clickable, no underline), the budget cannot move.</summary>
        private static IEnumerator PointsOff(Report r)
        {
            GravitasToolkit.Core.Options o = GravitasToolkit.Core.Options.Instance;
            bool was = o.DupeGenerationPoints;
            o.DupeGenerationPoints = false;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            try
            {
                CharacterContainer c = CardsShown().FirstOrDefault(x => x.stats.personality.model != GameTags.Minions.Models.Bionic);
                if (!r.Require(c != null, "a standard card"))
                {
                    yield break;
                }
                Ed?.Close();
                DupeEditor.Open(c);
                yield return Kit.Frames(4);
                if (!r.Require(Ed != null, "editor open"))
                {
                    yield break;
                }
                r.Check(!S.PointsAdjustable, "session: points not adjustable");
                r.Check(Ed.totalArea.Disabled && !Ed.totalUnderline.gameObject.activeSelf, "the total is not a click target (no underline)");
                Ed.TotalClicked();
                yield return Kit.Frames(1);
                r.Check(!Ed.PointsOpen && !Ed.PointsMinus.gameObject.activeSelf, "a click on it does nothing");
                r.Check(!S.StepBudget(1) && !S.PreviewBudgetStep(1).IsNone, "the budget cannot change", S.PreviewBudgetStep(1).ToString());
                yield return Shot(r, "points_off");
                Ed.Close();
            }
            finally
            {
                o.DupeGenerationPoints = was;
                GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            }
        }

        /// <summary>Customiser off (Never): the cards are the game's, its pencil back, no gear, no session.</summary>
        private static IEnumerator EditOff(Report r)
        {
            GravitasToolkit.Core.Options o = GravitasToolkit.Core.Options.Instance;
            DupeEditingMode was = o.DupeGeneration;
            o.DupeGeneration = DupeEditingMode.Never;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            try
            {
                foreach (CharacterContainer c in CardsShown())
                {
                    c.SetInfoText();
                }
                yield return Kit.Frames(3);
                foreach (CharacterContainer c in CardsShown())
                {
                    DupeCardDecor decor = c.GetComponent<DupeCardDecor>();
                    KButton pencil = c.characterNameTitle.editNameButton;
                    r.Check(!DupeCustomiser.CanEdit(c) && DupeCustomiser.Open(c) == null, c.stats.Name + ": no editing");
                    r.Check(pencil != null && pencil.gameObject.activeSelf, c.stats.Name + ": the game's pencil is back");
                    r.Check(decor == null || ((decor.Gear == null || !decor.Gear.gameObject.activeSelf) && (decor.Underline == null || !decor.Underline.gameObject.activeSelf)),
                        c.stats.Name + ": no gear, no underline");
                }
                yield return Shot(r, "edit_off_cards");
            }
            finally
            {
                o.DupeGeneration = was;
                GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
                foreach (CharacterContainer c in CardsShown())
                {
                    c.SetInfoText();
                }
            }
        }

        private static IEnumerator Open(Report r, int index)
        {
            CharacterContainer c = CardAt(index);
            if (!r.Require(c != null, "card " + index))
            {
                yield break;
            }
            // The standard-Duplicant steps need a standard card: a Bionic at this index gives way to the first standard one.
            if (c.stats.personality.model == GameTags.Minions.Models.Bionic)
            {
                c = CardsShown().FirstOrDefault(x => x.stats.personality.model != GameTags.Minions.Models.Bionic) ?? c;
            }
            DupeEditor.Open(c);
            yield return Kit.Frames(5);
            if (!r.Require(Ed != null, "editor open"))
            {
                yield break;
            }
            r.Check(Ed.Chooser == null && !Ed.PopoverOpen, "opens on the overview");
            if (!S.Bionic)
            {
                r.Equal(S.Left, int.Parse(Ed.transform.GetComponentsInChildren<LocText>(true).First(t => t.name == "Left").text), "toolbar shows the points left");
            }
            r.Check(Ed.CardView == null || Ed.CardView.Root.gameObject.activeSelf || Ed.ShortLayout, "live card shown");
            r.Info("window " + Ed.WinW + " x " + Ed.WinH + " at " + Ed.Scale + (Ed.ShortLayout ? " (short layout)" : ""));
        }

        private static IEnumerator Toolbar(Report r)
        {
            if (!r.Require(Ed != null, "editor open"))
            {
                yield break;
            }
            r.Check(Ed.UndoButton.Disabled == !S.CanUndo, "undo button follows the history");
            if (S.Bionic || S.State.Interests.Count == 0)
            {
                r.Info("Bionic: no points line");
                yield break;
            }
            int startBudget = S.Budget;
            int a = S.State.Interests[0].MainAttribute;
            foreach (DupeInterestInfo i in S.State.Interests)
            {
                if (S.PreviewStep(i.MainAttribute, -1).Allowed)
                {
                    a = i.MainAttribute;
                }
            }
            if (!S.PreviewStep(a, -1).Allowed && !S.PreviewStep(a, 1).Allowed)
            {
                Ed.TypePoints(S.Budget + 1);   // every level at its base and nothing left: one added point makes + possible
            }
            int left = S.Left;
            int level = S.Level(a);
            bool down = S.PreviewStep(a, -1).Allowed;
            Ed.Step(a, down ? -1 : 1);
            yield return Kit.Frames(1);
            r.Equal(level + (down ? -1 : 1), S.Level(a), "a step changes the level");
            r.Equal(left + (down ? 1 : -1), S.Left, "and the points left");
            r.Check(!Ed.UndoButton.Disabled, "undo enabled after a change");
            Ed.Undo();
            yield return Kit.Frames(1);
            r.Equal(level, S.Level(a), "undo restores the level");
            r.Check(!Ed.RedoButton.Disabled, "redo enabled after undo");
            Ed.Redo();
            r.Equal(level + (down ? -1 : 1), S.Level(a), "redo");
            Ed.Undo();
            // Points: a click on the total reveals − / +, a second click types it.
            int budget = S.Budget;
            Ed.SetPointsOpen(true);
            yield return Kit.Frames(1);
            r.Check(Ed.PointsMinus.gameObject.activeSelf && Ed.PointsPlus.gameObject.activeSelf, "the total's click shows − / +");
            r.Check(Ed.PointsPlus.GetComponent<UiRepeat>().Press(), "+ adds a point");
            r.Equal(budget + 1, S.Budget, "budget + 1");
            r.Equal(DupeRules.AttributeCap, S.Cap, "added points lift the cap to 20");
            r.Check(Ed.PointsMinus.GetComponent<UiRepeat>().Press(), "− takes it back");
            r.Equal(budget, S.Budget, "budget back");
            UnityEngine.EventSystems.PointerEventData press = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left,
            };
            UnityEngine.EventSystems.ExecuteEvents.Execute(Ed.PointsPlus.gameObject, press, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(Ed.PointsPlus.gameObject, press, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
            r.Equal(budget + 1, S.Budget, "a pointer press on + adds a point");
            Ed.PointsMinus.GetComponent<UiRepeat>().Press();
            Ed.TypePoints(99);
            r.Equal(DupeRules.MaxPoints, S.Budget, "typing is clamped to 40");
            Ed.TypePoints(-5);
            r.Check(S.Budget >= 0 && S.Left >= 0, "typing below what is spent is clamped");
            Ed.TypePoints(budget);
            Ed.SetPointsOpen(false);
            yield return Kit.Frames(1);
            r.Check(!Ed.PointsMinus.gameObject.activeSelf, "− / + hidden again");
            while (S.CanUndo)
            {
                Ed.Undo();
            }
            r.Equal(startBudget, S.Budget, "undo all");
            // The "?": pointing shows the ledger itself, leaving closes it; a click pins it; a second click closes it.
            UnityEngine.EventSystems.PointerEventData e = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            UnityEngine.EventSystems.ExecuteEvents.Execute(Ed.HelpButton.gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
            yield return Kit.Frames(2);
            r.Check(Ed.PopoverKind == DupePopoverKind.Breakdown && Ed.PopoverHoverOnly, "pointing opens the ledger");
            UnityEngine.EventSystems.ExecuteEvents.Execute(Ed.HelpButton.gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
            yield return Kit.RealSeconds(0.4f);
            yield return Kit.Frames(2);
            r.Check(!Ed.PopoverOpen, "leaving the \"?\" closes it");
            UnityEngine.EventSystems.ExecuteEvents.Execute(Ed.HelpButton.gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
            yield return Kit.Frames(2);
            Ed.TogglePopover(DupePopoverKind.Breakdown, (RectTransform)Ed.HelpButton.transform, true);
            r.Check(Ed.PopoverOpen && !Ed.PopoverHoverOnly, "a click pins it");
            Ed.TogglePopover(DupePopoverKind.Breakdown, (RectTransform)Ed.HelpButton.transform, true);
            r.Check(!Ed.PopoverOpen, "a second click closes it");
            UnityEngine.EventSystems.ExecuteEvents.Execute(Ed.HelpButton.gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
            DupeBreakdown b = S.Breakdown;
            r.Equal(b.Left, b.Rolled + b.Changed + b.PositiveTraits + b.NegativeTraits + b.TraitsPast4 + b.InterestPoints + b.InterestsPast3, "ledger adds up");
        }

        private static IEnumerator Interests(Report r)
        {
            if (!r.Require(Ed != null && !S.Bionic, "editor open on a standard Duplicant"))
            {
                yield break;
            }
            int before = S.State.Interests.Count;
            List<DupeInterestRow> rows = Ed.InterestRows;
            r.Equal(before, rows.Count, "one row per interest");
            DupeInterestRow row0 = rows[0];
            int a = row0.Attribute;
            int level = S.Level(a);
            if (row0.Plus.gameObject.activeSelf && !row0.Plus.Disabled)
            {
                row0.Plus.GetComponent<UiRepeat>().Press();
                r.Equal(level + 1, S.Level(a), "+ on the row");
                Ed.Undo();
            }
            else
            {
                r.Info("+ refused: " + S.PreviewStep(a, 1).Reason);
            }
            Ed.TypeLevel(a, 99);
            r.Check(S.Level(a) <= S.Cap, "typing a level is clamped to the cap", S.Level(a) + " cap " + S.Cap);
            while (S.CanUndo)
            {
                Ed.Undo();
            }
            // The chooser: Back reverts the visit.
            Ed.TypePoints(DupeRules.MaxPoints);
            int afterPoints = S.State.Interests.Count;
            Ed.OpenChooser(DupeEditor.InterestsChooser);
            yield return Kit.Frames(2);
            if (!r.Require(Ed.Chooser == DupeEditor.InterestsChooser && S.InChooser, "interest chooser open"))
            {
                yield break;
            }
            r.Check(Ed.FilterField != null && Ed.FilterField.gameObject.activeInHierarchy, "filter field shown");
            List<DupeOptionRow> options = Ed.Options;
            r.Equal(S.InterestChoices().Count, options.Count, "one option per interest not chosen");
            foreach (DupeOptionRow o in options)
            {
                DupePreview p = S.PreviewAddInterest(o.Interest);
                r.Check(o.Allowed == p.Allowed && o.PillText == Pill(p.LeftChange), o.Interest.Name + " pill is the true change", o.PillText + " vs " + Pill(p.LeftChange));
            }
            DupeOptionRow pick = options.FirstOrDefault(o => o.Allowed);
            if (pick != null)
            {
                pick.Press();
                r.Equal(afterPoints + 1, S.State.Interests.Count, "a click adds the interest");
            }
            Ed.ChooserBack();
            yield return Kit.Frames(1);
            r.Equal(afterPoints, S.State.Interests.Count, "Back reverts the visit");
            r.Check(!S.InChooser && Ed.Chooser == null, "chooser closed");
            // Up to six: the chooser closes itself; two columns past 3.
            Ed.OpenChooser(DupeEditor.InterestsChooser);
            for (int guard = 0; guard < 8 && Ed.Chooser != null; guard++)
            {
                DupeOptionRow next = Ed.Options.FirstOrDefault(o => o.Allowed);
                if (next == null)
                {
                    break;
                }
                Ed.PickInterest(next.Interest);
                yield return Kit.Frames(1);
            }
            r.Equal(DupeRules.MaxInterests, S.State.Interests.Count, "six interests");
            r.Check(Ed.Chooser == null, "the chooser closed itself at six");
            rows = Ed.InterestRows;
            if (!Ed.ShortLayout && rows.Count >= 2)
            {
                float x0 = ((RectTransform)rows[0].transform).anchoredPosition.x;
                float x1 = ((RectTransform)rows[1].transform).anchoredPosition.x;
                r.Check(x1 > x0 + 10f, "two columns past 3");
            }
            r.Check(!S.AddInterestReason.IsNone && Ed.AddInterestRow.Area.Disabled, "+ Add interest disabled with its reason", S.AddInterestReason.ToString());
            DupeInterestRow last = rows.Last();
            last.Remove.Press();
            yield return Kit.Frames(1);
            r.Equal(DupeRules.MaxInterests - 1, S.State.Interests.Count, "✕ removes an interest");
            yield return Shot(r, "interests_five");
            while (S.CanUndo)
            {
                Ed.Undo();
            }
            r.Equal(before, S.State.Interests.Count, "undo all");
        }

        private static IEnumerator Traits(Report r)
        {
            if (!r.Require(Ed != null && !S.Bionic, "editor open on a standard Duplicant"))
            {
                yield break;
            }
            int before = S.State.Traits.Count;
            r.Equal(before, Ed.TraitRows.Count, "one row per trait");
            foreach (DupeTraitRow row in Ed.TraitRows)
            {
                r.Check(row.PillText == Pill(-S.PreviewRemoveTrait(row.Trait).LeftChange), row.Trait.Name + ": row pill is its own price");
            }
            Ed.TypePoints(DupeRules.MaxPoints);
            Ed.OpenChooser(DupeEditor.TraitsChooser);
            yield return Kit.Frames(2);
            if (!r.Require(Ed.Chooser == DupeEditor.TraitsChooser, "trait chooser open"))
            {
                yield break;
            }
            r.Check(Ed.RerollButton.Disabled || !S.CanReroll, "Reroll disabled in a chooser");
            r.Check(!Ed.ResetButton.gameObject.activeSelf && Ed.BackButton.gameObject.activeSelf, "footer reads Back / OK");
            List<DupeTile> tiles = Ed.Tiles;
            r.Equal(S.TraitChoices(true).Count, tiles.Count, "positive tab: one tile per positive trait");
            foreach (DupeTile t in tiles)
            {
                DupePreview p = S.PreviewAddTrait(t.Trait);
                r.Check(t.Allowed == p.Allowed && t.PillText == Pill(p.LeftChange), t.Trait.Name + ": tile pill is the true change");
            }
            Ed.SetTab(false);
            r.Check(Ed.Tiles.All(t => t.Trait.Kind == DupeTraitKind.Negative), "negative tab");
            r.Equal(S.TraitChoices(false).Count, Ed.Tiles.Count, "negative tab: one tile per negative trait");
            Ed.SetFilter("a");
            List<DupeTile> found = Ed.Tiles;
            r.Check(found.Count > 0 && found.All(t => DupeEffects.Search(t.Trait).Contains("a")), "the filter matches name and effects");
            r.Check(found.Any(t => t.Trait.Kind == DupeTraitKind.Positive) && found.Any(t => t.Trait.Kind == DupeTraitKind.Negative), "the filter searches both tabs");
            yield return Shot(r, "chooser_filter");
            Ed.SetFilter("");
            r.Check(!Ed.PositiveTab, "clearing the filter keeps the tab");
            Ed.SetTab(true);
            Ed.SetSort(DupeSort.Name);
            List<string> names = Ed.Tiles.Select(t => t.Trait.Name).ToList();
            r.Check(names.Count > 1, "sorted by name", string.Join(", ", names.Take(4).ToArray()));
            Ed.SetSort(DupeSort.Points);
            List<int> prices = Ed.Tiles.Select(t => Math.Abs(t.Trait.Price)).ToList();
            r.Check(prices.SequenceEqual(prices.OrderBy(p => p)), "sorted by points");
            Ed.SetSort(DupeSort.Type);
            // Up to eight traits.
            for (int guard = 0; guard < 16 && S.State.Traits.Count < DupeRules.MaxTraits; guard++)
            {
                DupeTile next = Ed.Tiles.FirstOrDefault(t => t.Allowed);
                if (next == null)
                {
                    Ed.SetTab(!Ed.PositiveTab);
                    next = Ed.Tiles.FirstOrDefault(t => t.Allowed);
                }
                if (next == null)
                {
                    break;
                }
                int left = S.Left;
                DupePreview p = S.PreviewAddTrait(next.Trait);
                next.Press();
                yield return Kit.Frames(1);
                r.Equal(left + p.LeftChange, S.Left, "adding " + next.Trait.Name + " changes left by its pill");
            }
            r.Equal(DupeRules.MaxTraits, S.State.Traits.Count, "eight traits");
            r.Check(Ed.Tiles.All(t => !t.Allowed), "every tile dim at eight");
            yield return Shot(r, "chooser_eight");
            Ed.ChooserOk();
            yield return Kit.Frames(1);
            r.Check(Ed.Chooser == null && !S.InChooser, "OK keeps the picks and closes the chooser");
            r.Equal(DupeRules.MaxTraits, Ed.TraitRows.Count, "eight trait rows");
            r.Check(Ed.AddTraitRow.Area.Disabled, "+ Add trait disabled at eight");
            r.Check(Ed.CardView == null || Ed.CardView.Level >= 0, "card fits or scrolls", "level " + (Ed.CardView != null ? Ed.CardView.Level : -1));
            yield return Shot(r, "eight_traits");
            DupeTraitRow removable = Ed.TraitRows.FirstOrDefault(t => !t.Remove.Disabled && t.Remove.gameObject.activeSelf);
            if (removable != null)
            {
                removable.Remove.Press();
                r.Equal(DupeRules.MaxTraits - 1, S.State.Traits.Count, "✕ removes a trait");
            }
            while (S.CanUndo)
            {
                Ed.Undo();
            }
            r.Equal(before, S.State.Traits.Count, "undo all");
        }

        private static IEnumerator Popovers(Report r)
        {
            if (!r.Require(Ed != null, "editor open"))
            {
                yield break;
            }
            Ed.TogglePopover(DupePopoverKind.Outfit, (RectTransform)Ed.OutfitSlot.transform, true);
            yield return Kit.Frames(2);
            r.Check(Ed.PopoverKind == DupePopoverKind.Outfit, "outfit popover open");
            r.Equal(S.OutfitChoices().Count, Ed.Popover.OutfitTiles.Count, "one tile per owned outfit");
            yield return Shot(r, "pop_outfit");
            Ed.TogglePopover(DupePopoverKind.Outfit, (RectTransform)Ed.OutfitSlot.transform, true);
            r.Check(!Ed.PopoverOpen, "a second click on the row closes it");
            Ed.TogglePopover(DupePopoverKind.Outfit, (RectTransform)Ed.OutfitSlot.transform, true);
            DupeOutfitTile other = Ed.Popover.OutfitTiles.FirstOrDefault(t => t.OutfitId != S.State.Outfit);
            if (other != null)
            {
                other.Press();
                yield return Kit.Frames(1);
                r.Equal(other.OutfitId, S.State.Outfit, "a click picks the outfit");
                r.Check(!Ed.PopoverOpen, "and closes");
            }
            foreach (DupePopoverKind kind in new[] { DupePopoverKind.Stress, DupePopoverKind.Joy })
            {
                DupeSlot slot = kind == DupePopoverKind.Stress ? Ed.StressSlot : Ed.JoySlot;
                IReadOnlyList<DupeTraitInfo> choices = kind == DupePopoverKind.Stress ? S.StressChoices() : S.JoyChoices();
                if (slot.Fixed)
                {
                    r.Check(choices.Count <= 1, kind + ": a single choice is a plain row");
                    continue;
                }
                Ed.TogglePopover(kind, (RectTransform)slot.transform, true);
                yield return Kit.Frames(2);
                r.Equal(choices.Count, Ed.Popover.Rows.Count, kind + ": one row per choice");
                yield return Shot(r, "pop_" + kind.ToString().ToLowerInvariant());
                DupeTraitInfo current = kind == DupePopoverKind.Stress ? S.State.Stress : S.State.Joy;
                DupeListRow pick = Ed.Popover.Rows.FirstOrDefault(row => row.Value != current);
                if (pick != null)
                {
                    pick.Press();
                    yield return Kit.Frames(1);
                    r.Check((kind == DupePopoverKind.Stress ? S.State.Stress : S.State.Joy) == pick.Value, kind + ": a click picks it");
                }
            }
            while (S.CanUndo)
            {
                Ed.Undo();
            }
        }

        private static IEnumerator Escape(Report r)
        {
            if (!r.Require(Ed != null, "editor open"))
            {
                yield break;
            }
            Ed.TogglePopover(DupePopoverKind.Outfit, (RectTransform)Ed.OutfitSlot.transform, true);
            Ed.Escape();
            r.Check(!Ed.PopoverOpen && Ed != null, "Esc closes the popover first");
            if (!S.Bionic)
            {
                Ed.OpenChooser(DupeEditor.TraitsChooser);
                Ed.SetFilter("zz");
                yield return Kit.Frames(1);
                Ed.Escape();
                r.Check(Ed.Chooser != null && Ed.Filter.Length == 0, "then clears the filter");
                Ed.Escape();
                r.Check(Ed.Chooser == null, "then goes Back");
            }
            CharacterContainer card = Ed.Card;
            Ed.Escape();
            yield return Kit.Frames(2);
            r.Check(DupeEditor.Current == null, "with nothing open it is Cancel");
            DupeEditor.Open(card);
            yield return Kit.Frames(3);
        }

        private static IEnumerator CancelStep(Report r)
        {
            if (!r.Require(Ed != null, "editor open"))
            {
                yield break;
            }
            CharacterContainer card = Ed.Card;
            bool editedBefore = DupeCustomiser.IsEdited(card.stats);
            string traitsBefore = string.Join(",", card.stats.Traits.Select(t => t.Id).ToArray());
            if (!S.Bionic && S.State.Interests.Count > 0)
            {
                int a = S.State.Interests[0].MainAttribute;
                Ed.Step(a, S.PreviewStep(a, -1).Allowed ? -1 : 1);
            }
            Ed.Cancel();
            yield return Kit.Frames(2);
            r.Check(DupeEditor.Current == null, "Cancel closes");
            r.Equal(editedBefore, DupeCustomiser.IsEdited(card.stats), "the card is unchanged");
            r.Equal(traitsBefore, string.Join(",", card.stats.Traits.Select(t => t.Id).ToArray()), "its traits too");
            DupeEditor.Open(card);
            yield return Kit.Frames(3);
        }

        private static IEnumerator Commit(Report r)
        {
            if (!r.Require(Ed != null && !S.Bionic, "editor open on a standard Duplicant"))
            {
                yield break;
            }
            CharacterContainer card = Ed.Card;
            Ed.TypePoints(S.Budget + 2);
            int a = S.State.Interests[0].MainAttribute;
            int level = S.Level(a);
            string attrId = TUNING.DUPLICANTSTATS.ALL_ATTRIBUTES[a];
            Ed.Step(a, 1);
            Ed.Ok();
            yield return Kit.Frames(3);
            r.Check(DupeEditor.Current == null, "OK closes");
            r.Check(DupeCustomiser.IsEdited(card.stats), "the card's Duplicant is edited");
            card.stats.StartingLevels.TryGetValue(attrId, out int written);
            r.Equal(level + 1, written, "the level reached the card's stats");
            DupeCardDecor decor = card.GetComponent<DupeCardDecor>();
            r.Check(decor != null && decor.Chip != null && decor.Chip.gameObject.activeSelf, "points chip shown when points changed");
            yield return Shot(r, "card_chip");
            DupeEditor.Open(card);
            yield return Kit.Frames(3);
            r.Check(!Ed.ResetButton.Disabled, "Reset enabled on an edited Duplicant");
            Ed.Reset();
            r.Check(S.IsRolled, "Reset brings the roll back");
            Ed.Ok();
            yield return Kit.Frames(3);
            r.Check(!DupeCustomiser.IsEdited(card.stats), "OK after Reset: the card is the roll again");
            r.Check(decor.Chip == null || !decor.Chip.gameObject.activeSelf, "chip gone");
            DupeEditor.Open(card);
            yield return Kit.Frames(3);
        }

        private static IEnumerator Bionic(Report r)
        {
            if (!Game.IsDlcActiveForCurrentSave("DLC3_ID"))
            {
                r.Info("no Bionic Booster Pack in this colony: skipped");
                yield break;
            }
            if (!r.Require(Ed != null && S.CanReroll, "editor open where rerolls exist"))
            {
                yield break;
            }
            CharacterContainer card = Ed.Card;
            List<Tag> saved = card.permittedModels;
            card.permittedModels = new List<Tag> { GameTags.Minions.Models.Bionic };
            for (int i = 0; i < 10 && !S.Bionic; i++)
            {
                Ed.RerollDuplicant();
            }
            card.permittedModels = saved;
            yield return Kit.Frames(3);
            if (!r.Require(S.Bionic, "a Bionic Duplicant rolled"))
            {
                yield break;
            }
            r.Check(Ed.BionicSection != null && Ed.BionicSection.gameObject.activeSelf, "Bionic systems on the right");
            r.Check(Ed.InterestsSection == null || !Ed.InterestsSection.gameObject.activeSelf, "no interests");
            yield return Shot(r, "bionic");
            Ed.TogglePopover(DupePopoverKind.Booster, (RectTransform)Ed.BoosterRow.transform, true);
            yield return Kit.Frames(2);
            r.Equal(S.BoosterChoices().Count, Ed.Popover.Rows.Count, "booster chooser lists every starting booster");
            yield return Shot(r, "pop_booster");
            DupeListRow booster = Ed.Popover.Rows.FirstOrDefault(row => row.Value != S.Booster);
            if (booster != null)
            {
                booster.Press();
                r.Check(S.Booster == booster.Value, "a click picks the booster");
            }
            Ed.TogglePopover(DupePopoverKind.Bug, (RectTransform)Ed.BugRow.transform, true);
            yield return Kit.Frames(2);
            r.Equal(S.BugChoices().Count, Ed.Popover.Rows.Count, "bug chooser lists every bug");
            yield return Shot(r, "pop_bug");
            DupeListRow bug = Ed.Popover.Rows.FirstOrDefault(row => row.Value != S.Bug);
            if (bug != null)
            {
                bug.Press();
                r.Check(S.Bug == bug.Value, "a click picks the bug");
            }
            Ed.TogglePopover(DupePopoverKind.Stress, (RectTransform)Ed.StressSlot.transform, true);
            yield return Kit.Frames(2);
            r.Check(!Ed.StressSlot.Fixed ? Ed.Popover.Rows.Count == S.StressChoices().Count : S.StressChoices().Count <= 1, "Bionic stress reactions from BionicStressReactions");
            Ed.ClosePopover();
            Ed.Cancel();
            yield return Kit.Frames(2);
            DupeEditor.Open(card);
            yield return Kit.Frames(3);
        }

        private static IEnumerator Pod(Report r)
        {
            if (!r.Require(Components.Telepads.Count > 0, "a Printing Pod"))
            {
                yield break;
            }
            ImmigrantScreen.InitializeImmigrantScreen(Components.Telepads[0]);
            yield return Kit.Frames(15);
            r.Check(ImmigrantScreen.instance != null && ImmigrantScreen.instance.isActiveAndEnabled, "pod screen open");
            yield return Shot(r, "pod");
        }

        private static IEnumerator CarePackages(Report r)
        {
            ImmigrantScreen screen = ImmigrantScreen.instance;
            CarePackageContainer card = screen != null && screen.containers != null ? screen.containers.OfType<CarePackageContainer>().FirstOrDefault(c => c != null && c.isActiveAndEnabled) : null;
            if (card == null)
            {
                r.Info("no care package on offer: skipped");
                yield break;
            }
            DupeCarePackageDecor decor = card.GetComponent<DupeCarePackageDecor>();
            r.Check(decor != null && decor.Button != null && decor.Button.gameObject.activeInHierarchy, "▾ in the package's name bar");
            DupeCarePackageWindow w = DupeCarePackageWindow.Open(card);
            yield return Kit.Frames(4);
            if (!r.Require(w != null, "chooser open"))
            {
                yield break;
            }
            List<DupeCarePackage> eligible = DupeCustomiser.EligibleCarePackages();
            r.Equal(eligible.Count, w.Rows.Count, "one row per eligible package");
            r.Check(w.FilterField.isFocused || w.FilterField.gameObject.activeInHierarchy, "filter shown");
            yield return Shot(r, "cp_chooser");
            CarePackageInfo before = card.info;
            DupePackageRow other = w.Rows.FirstOrDefault(row => row.Package.Info != before);
            string part = other != null && other.Package.Name.Length > 3 ? other.Package.Name.Substring(0, 3) : "";
            w.SetFilter(part);
            r.Check(w.Rows.All(row => row.Package.Name.ToLowerInvariant().Contains(part.ToLowerInvariant()) || row.Package.Group.ToLowerInvariant().Contains(part.ToLowerInvariant())), "the filter narrows the list");
            w.SetFilter("");
            other = w.Rows.FirstOrDefault(row => row.Package.Info != before);
            if (other != null)
            {
                other.Press();
                yield return Kit.Frames(3);
                r.Check(DupeCarePackageWindow.Current == null, "a click picks and closes");
                r.Check(card.info == other.Package.Info, "the card shows the chosen package");
            }
            w = DupeCarePackageWindow.Open(card);
            yield return Kit.Frames(2);
            CarePackageInfo kept = card.info;
            w.Close();
            yield return Kit.Frames(2);
            r.Check(DupeCarePackageWindow.Current == null && card.info == kept, "✕ leaves it unchanged");
        }

        private static IEnumerator Shots(Report r, string prefix)
        {
            CharacterContainer card = Ed != null ? Ed.Card : CardAt(0);
            if (Ed != null)
            {
                Ed.Close();
                yield return Kit.Frames(3);
            }
            yield return Shot(r, prefix + "_cards");
            if (card == null || !DupeCustomiser.CanEdit(card))
            {
                yield break;
            }
            card.GetComponent<DupeCardDecor>()?.BeginRename();
            yield return Shot(r, prefix + "_card_rename");
            card.GetComponent<DupeCardDecor>()?.FinishRename(false);
            DupeEditor.Open(card);
            yield return Kit.Frames(5);
            if (Ed == null)
            {
                yield break;
            }
            yield return Shot(r, prefix + "_editor");
            if (!S.Bionic)
            {
                Ed.SetPointsOpen(true);
                yield return Shot(r, prefix + "_points_open");
                Ed.SetPointsOpen(false);
                Ed.TogglePopover(DupePopoverKind.Breakdown, (RectTransform)Ed.HelpButton.transform, true);
                yield return Shot(r, prefix + "_ledger");
                Ed.ClosePopover();
                Ed.CardView?.BeginRename();
                yield return Shot(r, prefix + "_editor_rename");
                Ed.EndAllEdits();
                Ed.OpenChooser(DupeEditor.TraitsChooser);
                yield return Shot(r, prefix + "_traits_positive");
                Ed.SetTab(false);
                yield return Shot(r, prefix + "_traits_negative");
                Ed.SetFilter("gr");
                yield return Shot(r, prefix + "_traits_filter");
                Ed.TogglePopover(DupePopoverKind.Breakdown, (RectTransform)Ed.HelpButton.transform, true);
                yield return Shot(r, prefix + "_traits_ledger");
                Ed.ClosePopover();
                Ed.ChooserBack();
                Ed.OpenChooser(DupeEditor.InterestsChooser);
                yield return Shot(r, prefix + "_interests_chooser");
                Ed.ChooserBack();
            }
            foreach (DupePopoverKind kind in new[] { DupePopoverKind.Outfit, DupePopoverKind.Stress, DupePopoverKind.Joy })
            {
                DupeSlot slot = kind == DupePopoverKind.Outfit ? Ed.OutfitSlot : kind == DupePopoverKind.Stress ? Ed.StressSlot : Ed.JoySlot;
                if (slot == null || slot.Fixed)
                {
                    continue;
                }
                Ed.TogglePopover(kind, (RectTransform)slot.transform, true);
                yield return Shot(r, prefix + "_pop_" + kind.ToString().ToLowerInvariant());
                Ed.ClosePopover();
            }
            if (ImmigrantScreen.instance != null && ImmigrantScreen.instance.isActiveAndEnabled)
            {
                Ed.Close();
                CarePackageContainer pkg = ImmigrantScreen.instance.containers.OfType<CarePackageContainer>().FirstOrDefault(c => c != null && c.isActiveAndEnabled);
                if (pkg != null && DupeCarePackageWindow.Open(pkg) != null)
                {
                    yield return Shot(r, prefix + "_care_packages");
                    DupeCarePackageWindow.Current?.Close();
                }
            }
        }

        private static IEnumerator Close(Report r)
        {
            Ed?.Close();
            DupeCarePackageWindow.Current?.Close();
            yield return Kit.Frames(2);
            r.Check(DupeEditor.Current == null && DupeCarePackageWindow.Current == null, "closed");
        }
    }
}
