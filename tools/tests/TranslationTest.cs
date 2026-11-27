// Translations (documentation/translations.md): a pseudo-locale proves every text goes through the string table.
// The pseudo-locale is test-only and never shipped: each English text wrapped in [ ], its letters accented and made ~30 %
// longer ("[Ápplý~~]"), placeholders {n} and <tags> kept, so the game accepts it and any English left on screen stands out.
// It is written as translations\en.po into the mod folder of the running profile (the run home's in background mode);
// English is the run home's language, so the next start loads it like a real translation.
// ';'-separated steps:
//   write        writes the pseudo-locale to <mod>\translations\en.po (takes effect at the next start)
//   live         loads that file now (for windows opened later in this session; start-time texts stay as they are)
//   check        the pseudo-locale is loaded: tables, option and feature texts, and start-time texts (room types, schedule
//                block, story traits, buildings, status items) read through the game are pseudo
//   options      opens the options screen, checks its texts, screenshots (and with one card open), closes
//   nc           main menu: opens the New colony window, checks its texts, screenshots, closes
//   dupe         colony start ("Choose three Duplicants"): opens the customiser on card 0, checks, screenshots, closes
//   ach          in a colony: the achievements window          bp   in a colony: the Blueprints selector (empty library)
//   perf[:measure]  the performance monitor (option turned on for the step, then back): badge, then the window's Colony,
//                Frame and Hitches tabs; in a colony the game runs unpaused meanwhile (the Frame tab waits for its timers).
//                ":measure" (colony) first runs a measuring pass, then also checks the cost list with its largest group
//                opened. Main menu or colony.
//   scale:<f>    sets the game's UI scale (not saved)
//   english      puts every text back to English in this session
//   clean        deletes <mod>\translations\en.po
// Screenshots: <Kit.StateDir>\trshots\<name>_<width>x<height>_<scale>.png. Leftovers: lines "LEFTOVER <where>: <text>"
// (a visible text that is one of the mod's English texts) fail the test; lines "REVIEW" list the rest of the visible text
// that is not pseudo (game names, numbers) for a look.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeGeneration.Ui;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Features.PerfMonitor;
using UnityEngine;

namespace ToolkitTests
{
    public static class TranslationTest
    {
        private static string PseudoPath => Path.Combine(Translations.Folder, "en.po");

        private static float scale = 1f;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("Translation " + arg, output);
            foreach (string raw in (arg ?? string.Empty).Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0)
                {
                    continue;
                }
                r.Info("> " + step);
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? string.Empty : step.Substring(colon + 1);
                IEnumerator body = null;
                switch (name)
                {
                    case "write": Write(r); break;
                    case "live": Live(r); break;
                    case "check": Check(r); break;
                    case "options": body = OptionsStep(r); break;
                    case "nc": body = NewColonyStep(r); break;
                    case "dupe": body = DupeStep(r); break;
                    case "ach": body = AchievementsStep(r); break;
                    case "bp": body = BlueprintsStep(r); break;
                    case "perf": body = PerfStep(r, rest == "measure"); break;
                    case "scale": body = Scale(r, rest); break;
                    case "english": Translations.ResetToEnglish(); r.Check(Translations.LoadedCode == null, "back to English"); break;
                    case "clean":
                        if (File.Exists(PseudoPath))
                        {
                            File.Delete(PseudoPath);
                        }
                        r.Check(!File.Exists(PseudoPath), "pseudo-locale removed");
                        break;
                    default: r.Check(false, "unknown step " + step); break;
                }
                if (body != null)
                {
                    yield return body;
                }
            }
            r.Summary();
        }

        // ---- The pseudo-locale --------------------------------------------------------------------------------------

        /// <summary>"[" + accented text + ~30 % "~" + "]"; leading spaces stay outside, {..} and &lt;..&gt; untouched.</summary>
        internal static string Pseudo(string english)
        {
            int lead = 0;
            while (lead < english.Length && english[lead] == ' ')
            {
                lead++;
            }
            StringBuilder s = new StringBuilder(english.Length * 2);
            s.Append(english, 0, lead).Append('[');
            for (int i = lead; i < english.Length; i++)
            {
                char c = english[i];
                if (c == '<' || c == '{')
                {
                    char close = c == '<' ? '>' : '}';
                    int end = english.IndexOf(close, i);
                    if (end > i)
                    {
                        s.Append(english, i, end - i + 1);
                        i = end;
                        continue;
                    }
                }
                s.Append(Accent(c));
            }
            int letters = english.Count(char.IsLetter);
            s.Append('~', Math.Max(1, (int)Math.Ceiling(letters * 0.3)));
            s.Append(']');
            return s.ToString();
        }

        private static char Accent(char c)
        {
            switch (c)
            {
                case 'a': return 'á';
                case 'e': return 'é';
                case 'i': return 'í';
                case 'o': return 'ö';
                case 'u': return 'ü';
                case 'y': return 'ý';
                case 'A': return 'Á';
                case 'E': return 'É';
                case 'I': return 'Í';
                case 'O': return 'Ö';
                case 'U': return 'Ü';
                default: return c;
            }
        }

        private static void Write(Report r)
        {
            if (!r.Require(Translations.Folder != null, "mod folder known"))
            {
                return;
            }
            Directory.CreateDirectory(Translations.Folder);
            StringBuilder po = new StringBuilder();
            po.Append("msgid \"\"\nmsgstr \"\"\n\"Language: en\\n\"\n\n");
            int n = 0;
            foreach (KeyValuePair<string, string> pair in Translations.English.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                po.Append("msgctxt \"").Append(pair.Key).Append("\"\n");
                po.Append("msgid \"").Append(Translations.Escape(pair.Value)).Append("\"\n");
                po.Append("msgstr \"").Append(Translations.Escape(Pseudo(pair.Value))).Append("\"\n\n");
                n++;
            }
            File.WriteAllText(PseudoPath, po.ToString(), new UTF8Encoding(false));
            r.Check(n > 1000, "pseudo-locale written", n + " texts to " + PseudoPath);
        }

        private static void Live(Report r)
        {
            if (!r.Require(File.Exists(PseudoPath), "pseudo-locale file exists"))
            {
                return;
            }
            int count = Translations.LoadFile(PseudoPath, "en");
            r.Check(count == Translations.English.Count, "every text replaced", count + " of " + Translations.English.Count);
        }

        // ---- Checks ---------------------------------------------------------------------------------------------------

        private static bool IsPseudo(string text) => text != null && text.Contains('[') && text.Contains('~');

        private static void Check(Report r)
        {
            r.Check(Translations.LoadedCode != null, "a translation is loaded", Translations.LoadedCode ?? "none");
            r.Check(IsPseudo(OptionsText.WindowTitle), "table field", OptionsText.WindowTitle);
            r.Check(IsPseudo((string)OptionsText.Apply + string.Empty), "LocString.ToString through the string table", OptionsText.Apply.ToString());
            r.Check(IsPseudo(Translations.Option("ZoomOut", "NAME", "Zoom out further")), "option title", Translations.Option("ZoomOut", "NAME", "x"));
            r.Check(IsPseudo(Translations.Feature("Blueprints", "SUMMARY", "x")), "feature summary", Translations.Feature("Blueprints", "SUMMARY", "x"));
            // Texts the game copied at start-up (only pseudo when the file was there at start).
            CheckGame(r, "room type", Db.Get().RoomTypes.TryGet("GravitasToolkit_Workshop")?.Name);
            CheckGame(r, "schedule block", Db.Get().ScheduleBlockTypes.TryGet("GravitasToolkit_Exercise")?.Name);
            CheckGame(r, "story trait (game's key)", Strings.Get("STRINGS.GRAVITASTOOLKIT.STORY_TRAITS.DEMOLIOR.NAME").String);
            CheckGame(r, "building name", Strings.Get("STRINGS.BUILDINGS.PREFABS.GRAVITASTOOLKIT_NATURALBACKWALL.NAME").String);
            CheckGame(r, "building effect", Strings.Get("STRINGS.BUILDINGS.PREFABS.GRAVITASTOOLKIT_GENESHUFFLER.EFFECT").String);
            CheckGame(r, "WasteNot slider title (by key)", Strings.Get(GravitasToolkit.Features.WasteNot.SliderTitleKey).String);
            Klei.AI.Effect gallery = Db.Get().effects.TryGet("GravitasToolkit_RoomGallery");
            CheckGame(r, "effect name", gallery?.Name);
            ChoreType exercise = Db.Get().ChoreTypes.TryGet("GravitasToolkit_Exercise");
            CheckGame(r, "chore type", exercise?.Name);
        }

        private static void CheckGame(Report r, string what, string text)
        {
            if (text == null)
            {
                r.Info(what + ": not present in this game (DLC or option off)");
                return;
            }
            r.Check(IsPseudo(text), what + " is translated", text);
        }

        /// <summary>The mod's English texts worth looking for on screen: whole texts with a letter, no placeholder.</summary>
        private static HashSet<string> EnglishTexts()
        {
            HashSet<string> set = new HashSet<string>();
            foreach (string text in Translations.English.Values)
            {
                string t = ToolkitProbe.Ui.StripTags(text).Trim();
                if (t.Length >= 3 && t.IndexOf('{') < 0 && t.Any(char.IsLetter))
                {
                    set.Add(t);
                }
            }
            return set;
        }

        private static readonly Regex Bracketed = new Regex(@"\[[^\[\]]*\]", RegexOptions.Compiled);
        private static readonly Regex Word = new Regex(@"[A-Za-z]{2,}", RegexOptions.Compiled);

        /// <summary>Accents or padding: a piece of a pseudo text cut by the screen (a first sentence, a line).</summary>
        private static readonly Regex Pseudoish = new Regex(@"[áéíöüýÁÉÍÖÜ]|~", RegexOptions.Compiled);

        /// <summary>Fails for any visible text (or line of one) that is one of the mod's English texts; lists what else
        /// is not pseudo for review.</summary>
        private static void Leftovers(Report r, string where, GameObject root)
        {
            HashSet<string> english = EnglishTexts();
            List<string> leftovers = new List<string>();
            SortedSet<string> review = new SortedSet<string>();
            foreach (TMPro.TMP_Text tmp in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
            {
                string text = ToolkitProbe.Ui.StripTags(tmp.text);
                foreach (string line in text.Split('\n'))
                {
                    string t = line.Trim();
                    if (t.Length == 0)
                    {
                        continue;
                    }
                    if (english.Contains(t))
                    {
                        leftovers.Add(t);
                        continue;
                    }
                    string rest = t;
                    for (string before = null; before != rest;)
                    {
                        before = rest;
                        rest = Bracketed.Replace(rest, " ");
                    }
                    if (Word.IsMatch(rest) && !Pseudoish.IsMatch(rest))
                    {
                        review.Add(tmp.name + ": " + t);
                    }
                }
            }
            foreach (string t in leftovers.Distinct())
            {
                r.Info("LEFTOVER " + where + ": " + t);
            }
            foreach (string t in review.Take(120))
            {
                r.Info("REVIEW " + where + ": " + t);
            }
            r.Check(leftovers.Count == 0, where + ": no English text of the mod left", leftovers.Count + " leftovers, " + review.Count + " to review");
        }

        // ---- Windows ----------------------------------------------------------------------------------------------------

        private static IEnumerator OptionsStep(Report r)
        {
            OptionsScreenHooks.Open();
            yield return Kit.Frames(6);
            OptionsScreen screen = OptionsScreen.current;
            if (!r.Require(screen != null, "options screen open"))
            {
                yield break;
            }
            try
            {
                Leftovers(r, "options", screen.screen.gameObject);
                yield return Shot(r, "options");
                var card = screen.cards.FirstOrDefault(c => c.Entry.Id == "Blueprints") ?? screen.cards.FirstOrDefault();
                if (card != null)
                {
                    screen.ToggleExpanded(card);
                    yield return Kit.Frames(4);
                    Leftovers(r, "options card " + card.Entry.Id, screen.screen.gameObject);
                    yield return Shot(r, "options_card");
                }
                var dupeCard = screen.cards.FirstOrDefault(c => c.Entry.Id == "DupeGeneration");
                if (dupeCard != null)
                {
                    screen.ToggleExpanded(dupeCard);
                    yield return Kit.Frames(4);
                    Leftovers(r, "options card DupeGeneration", screen.screen.gameObject);
                    yield return Shot(r, "options_card_choice");
                }
            }
            finally
            {
                OptionsScreen.current?.screen.Deactivate();
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator NewColonyStep(Report r)
        {
            if (!r.Require(MainMenu.Instance != null, "in the main menu"))
            {
                yield break;
            }
            IColonySetupService service = NewColonyFeature.Service;
            if (!r.Require(service != null, "New colony option on"))
            {
                yield break;
            }
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            NewColonyFeature.Window.Open(service, service.CreateFromCurrentSettings());
            yield return Kit.Frames(8);
            if (!r.Require(NcWindow.Current != null, "New colony window open"))
            {
                yield break;
            }
            try
            {
                Leftovers(r, "new colony", NcWindow.Current.gameObject);
                yield return Shot(r, "newcolony");
            }
            finally
            {
                NcWindow.Current?.Close();
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator DupeStep(Report r)
        {
            List<CharacterContainer> cards = CharacterContainer.containers == null ? new List<CharacterContainer>()
                : CharacterContainer.containers.Where(c => c != null && c.stats != null && c.isActiveAndEnabled).ToList();
            if (!r.Require(cards.Count > 0, "selection cards shown"))
            {
                yield break;
            }
            CharacterContainer card = cards.FirstOrDefault(c => c.stats.personality.model != GameTags.Minions.Models.Bionic) ?? cards[0];
            yield return Shot(r, "dupe_cards");
            DupeEditor.Open(card);
            yield return Kit.Frames(8);
            if (!r.Require(DupeEditor.Current != null, "customiser open"))
            {
                yield break;
            }
            try
            {
                Leftovers(r, "duplicant customiser", DupeEditor.Current.gameObject);
                yield return Shot(r, "dupe_editor");
            }
            finally
            {
                DupeEditor.Current?.Close();
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator AchievementsStep(Report r)
        {
            var feature = Kit.Feature("AchievementTracker") as GravitasToolkit.Features.AchievementTracker;
            if (!r.Require(feature != null && feature.Active, "achievement tracker on"))
            {
                yield break;
            }
            feature.ToggleWindow();
            yield return Kit.Frames(8);
            if (!r.Require(feature.window != null && feature.window.IsOpen, "achievements window open"))
            {
                yield break;
            }
            try
            {
                Leftovers(r, "achievements", feature.window.screen.gameObject);
                yield return Shot(r, "achievements");
            }
            finally
            {
                if (feature.window != null && feature.window.IsOpen)
                {
                    feature.ToggleWindow();
                }
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator BlueprintsStep(Report r)
        {
            string temp = Path.Combine(Kit.StateDir, "trbp");
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, true);
            }
            Directory.CreateDirectory(temp);
            GravitasToolkit.Features.Blueprints.BlueprintLibrary.UseRootForTests(temp);
            try
            {
                GravitasToolkit.Features.Blueprints.Ui.BpHost.ShowSelector();
                yield return Kit.Frames(6);
                if (r.Require(GravitasToolkit.Features.Blueprints.Ui.BpHost.SelectorVisible, "Blueprints selector shown"))
                {
                    Leftovers(r, "blueprints", GravitasToolkit.Features.Blueprints.Ui.BpHost.Root.gameObject);
                    yield return Shot(r, "blueprints");
                }
            }
            finally
            {
                GravitasToolkit.Features.Blueprints.Ui.BpHost.CloseAll();
                GravitasToolkit.Features.Blueprints.BlueprintLibrary.UseRootForTests(null);
            }
            // The toolbar button goes with CloseAll; a new one once the old one is really gone.
            yield return Kit.Frames(2);
            GravitasToolkit.Features.Blueprints.Ui.BpHost.CreateToolbarButton(ToolMenu.Instance);
            yield return Kit.Frames(3);
        }

        private static IEnumerator PerfStep(Report r, bool measure)
        {
            Options options = Options.Instance;
            bool wasOn = options.PerfMonitor;
            bool colony = Game.Instance != null;
            bool wasPaused = colony && Kit.Paused;
            options.PerfMonitor = true;
            FeatureRegistry.ApplyOptions();
            yield return Kit.Frames(6);
            try
            {
                if (colony)
                {
                    Kit.Unpause();
                }
                yield return Kit.RealSeconds(1.5f);
                if (colony)
                {
                    PerfMeter meter = PerfMeter.Current;
                    if (!r.Require(meter != null, "frame rate meter shown"))
                    {
                        yield break;
                    }
                    Leftovers(r, "perf meter", meter.gameObject);
                    ToolTip tip = meter.GetComponent<ToolTip>();
                    tip.RebuildDynamicTooltip();
                    int lines = 0, pseudo = 0;
                    for (int i = 0; i < tip.multiStringCount; i++)
                    {
                        string line = tip.GetMultiString(i);
                        if (line.Length == 0) continue;
                        lines++;
                        if (IsPseudo(line)) pseudo++; else r.Info("meter tooltip line not pseudo: " + line);
                    }
                    r.Check(lines > 0 && pseudo == lines, "meter tooltip translated", pseudo + " of " + lines + " lines");
                }
                PerfOverlay o = PerfOverlay.Current != null ? PerfOverlay.Current : PerfOverlay.Create();
                if (!r.Require(o != null, "performance window built"))
                {
                    yield break;
                }
                if (colony && measure)
                {
                    PerfScan.Start();
                    bool[] done = { false };
                    yield return Kit.Until(() => !PerfScan.Busy, 90f, done);
                    r.Check(done[0] && PerfScan.Result != null, "measuring pass finished", PerfScan.Problem ?? (PerfScan.Busy ? PerfScan.State.ToString() : "no result"));
                }
                o.Window.Show();
                yield return Kit.Frames(4);
                string[] names = { "colony", "frame", "hitches" };
                for (int tab = 0; tab < 3; tab++)
                {
                    o.Window.ClickTab(tab);
                    if (colony && tab == 1)
                    {
                        // The Frame tab's rows read "–" until its timers have measured for a while.
                        bool[] ready = { false };
                        yield return Kit.Until(() => PerfFrame.Live, 20f, ready);
                        yield return Kit.RealSeconds(PerfFrame.ReadySeconds + 2f);
                    }
                    yield return Kit.Frames(4);
                    o.RefreshTexts();
                    yield return Kit.Frames(4);
                    Leftovers(r, "perf " + names[tab], o.gameObject);
                    yield return Shot(r, "perf_" + names[tab]);
                    if (tab == 0 && colony && PerfScan.Result != null)
                    {
                        // The cost list with its largest group opened (part names, units, notes).
                        PerfScanResult res = PerfScan.Result;
                        int best = -1;
                        for (int g = 0; g < PerfGroups.Count; g++)
                        {
                            if (res.Groups[g].Parts.Count > 0 && (best < 0 || res.Groups[g].Ms > res.Groups[best].Ms))
                            {
                                best = g;
                            }
                        }
                        if (best >= 0)
                        {
                            o.Window.Colony.ToggleGroup(best);
                            yield return Kit.Frames(4);
                            RectTransform row = o.Window.Colony.GroupRow(best);
                            o.Window.Colony.Scroll.Reveal(-row.anchoredPosition.y - 40f, -row.anchoredPosition.y + 200f);
                            yield return Kit.Frames(4);
                            Leftovers(r, "perf colony costs", o.gameObject);
                            yield return Shot(r, "perf_colony_costs");
                            o.Window.Colony.Scroll.SetOffset(1e6f);
                            yield return Kit.Frames(4);
                            yield return Shot(r, "perf_colony_notes");
                        }
                    }
                }
            }
            finally
            {
                PerfOverlay.Current?.Window?.Close();
                options.PerfMonitor = wasOn;
                FeatureRegistry.ApplyOptions();
                if (wasPaused)
                {
                    Kit.Pause();
                }
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator Scale(Report r, string value)
        {
            scale = float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>())
            {
                s.SetUserScale(scale);
            }
            yield return Kit.Frames(6);
            r.Info("UI scale " + value);
        }

        private static IEnumerator Shot(Report r, string name)
        {
            yield return Kit.Frames(4);
            string dir = Path.Combine(Kit.StateDir, "trshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + "_" + Screen.width + "x" + Screen.height + "_" + Mathf.RoundToInt(scale * 100f) + ".png");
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
            bool[] done = { false };
            yield return Kit.Until(() => File.Exists(path) && new FileInfo(path).Length > 0, 10f, done);
            yield return Kit.Frames(2);
            r.Check(done[0], "screenshot " + name, path);
        }
    }
}
