// GravitasToolkit options screen (Core\OptionsScreen): model, window, search, edits, cancel/apply, pause-menu entry, fallback,
// the All / On / Off / Edited filter (lists, counts, search, edits that move nothing, saved at once).
// Run at the main menu:  <toolbox>\harness\oniprobe.ps1 start -MainMenu ; <toolbox>\harness\oniprobe.ps1 test tools\tests\OptionsScreenTest.cs
// Run in a colony:       <toolbox>\harness\oniprobe.ps1 test tools\tests\OptionsScreenTest.cs OniTests.OptionsScreenTest.Run game
// arg "shots" waits 15 s at each look-worthy moment for oniprobe.ps1 send "screenshot".
// config.json is backed up first and restored at the end (bytes compared), so the owner's settings are untouched.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class OptionsScreenTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("OptionsScreen " + arg, output);
            bool shots = arg != null && arg.Contains("shots");
            string path = POptions.GetConfigFilePath(typeof(Options));
            byte[] original = File.Exists(path) ? File.ReadAllBytes(path) : null;
            r.Info("config: " + path + (original == null ? " (absent)" : " " + original.Length + " bytes"));

            // 1. Model: built from the registry and Options, nothing dropped, nothing doubled.
            OptionsModel model = OptionsModel.Load();
            int optionProps = typeof(Options).GetProperties().Count(p => p.GetCustomAttribute<OptionAttribute>() != null);
            r.Equal(optionProps, model.AllOptions.Count, "every [Option] property in the model (Windows: none hidden)");
            r.Equal(FeatureRegistry.All.Count, model.Features.Count(f => f.Feature != null), "one entry per registered feature");
            List<FeatureEntry> other = model.Features.Where(f => f.Category == FeatureCategory.Other).ToList();
            r.Check(other.Count == 0, "no option or feature under Other", string.Join(",", other.Select(f => f.Id)));
            List<string> masterless = model.Features.Where(f => f.Master == null).Select(f => f.Id).ToList();
            r.Info("features without one on/off option: " + string.Join(",", masterless) + " (expected DupeGeneration, WasteNot)");
            foreach (FeatureEntry f in model.Features)
            {
                r.Info(f.Category + " | " + f.Id + " | " + f.Title + " | restart=" + f.RestartRequired + " | tags=" + f.Tags + " | dlc=" + f.Dlc
                    + " | opts=" + f.Options.Count + " | " + f.Summary);
                foreach (OptionEntry o in f.Options)
                {
                    r.Info("    " + o.Property.Name + " -> \"" + o.Label + "\" unit=\"" + o.Unit + "\" kind=" + o.Kind + (o.Logarithmic ? " log" : ""));
                }
                // Resolve falls back to an invisible square, never null: the feature's own icon must not end there.
                Sprite icon = OptionsIcons.Resolve(out Color _, f.Info?.Icon);
                r.Check(f.Info == null || icon != OptionsIcons.blank, "icon of " + f.Id + " resolves", f.Info?.Icon);
            }

            // 2. Open: one window, tabs, a card per feature; nothing written.
            OptionsScreenHooks.Open();
            yield return Kit.Frames(5);
            OptionsScreen screen = OptionsScreen.current;
            if (!r.Require(screen != null && screen.screen != null, "screen open", ""))
            {
                Restore(path, original, r);
                r.Summary();
                yield break;
            }
            r.Equal(model.Features.Count, screen.cards.Count, "card count");
            r.Info("tabs: " + string.Join(" / ", screen.tabs.Select(t => t.LastText)));
            RectTransform dialogRt = (RectTransform)screen.screen.transform;
            Canvas canvas = screen.screen.GetComponentInParent<Canvas>(true).rootCanvas;
            r.Info("window " + dialogRt.rect.size + " on canvas " + ((RectTransform)canvas.transform).rect.size + " scale " + canvas.scaleFactor
                + " screen " + Screen.width + "x" + Screen.height + " help pane " + screen.showHelpPane);
            r.Check(screen.heading.rectTransform.rect.height >= 12f, "heading line has height", screen.heading.rectTransform.rect.height.ToString());
            r.Check(screen.status.rectTransform.rect.height >= 12f, "status line has height", screen.status.rectTransform.rect.height.ToString());
            float viewport = screen.cardScroll.viewport.rect.width;
            var widest = screen.cards.Where(c => c.Root.activeSelf).OrderByDescending(c => ((RectTransform)c.Root.transform).rect.width).First();
            r.Check(((RectTransform)widest.Root.transform).rect.width <= viewport + 1f, "cards fit the list width", widest.Entry.Id + " vs " + viewport);
            if (shots) yield return Kit.RealSeconds(15f);

            // 3. Search across tabs.
            screen.search.text = "pipe";
            yield return Kit.Frames(2);
            List<string> found = screen.cards.Where(c => c.Root.activeSelf).Select(c => c.Entry.Id).ToList();
            r.Info("search 'pipe': " + string.Join(",", found));
            r.Check(found.Contains("DrywallHidesPipes") && found.Contains("PipedSuperComputer"), "search finds by name and description", "");
            screen.search.text = "zzzz-nothing";
            yield return Kit.Frames(2);
            r.Check(screen.emptyNote.activeSelf, "empty note on no match", "");
            screen.search.text = string.Empty;
            yield return Kit.Frames(2);

            // 4. Expand a card with every control type: RemoteWork (toggles, numbers), DupeGeneration (choice).
            foreach (string id in new[] { "RemoteWork", "DupeGeneration", "SensorLimits" })
            {
                var card = screen.cards.First(c => c.Entry.Id == id);
                screen.ToggleExpanded(card);
                yield return Kit.Frames(2);
                r.Check(card.Body != null && card.Body.activeSelf && card.Controls.Count == card.Entry.Options.Count, "card " + id + " opens with its rows", card.Controls.Count.ToString());
            }
            if (shots) yield return Kit.RealSeconds(15f);

            // 5. Edits: a master off greys its rows; a typed number is clamped; status counts; Cancel writes nothing.
            var remote = screen.cards.First(c => c.Entry.Id == "RemoteWork");
            bool remoteBefore = remote.Entry.Master.GetBool(screen.model.Working);
            remote.Entry.Master.Set(screen.model.Working, !remoteBefore);
            screen.OnValueChanged(remote, remote.Entry.Master);
            r.Check(remote.OptionsGroup.alpha < 1f == remoteBefore, "rows greyed when the master is off", remote.OptionsGroup.alpha.ToString());
            var range = remote.Controls.First(c => c.Option.Property.Name == "RemoteWorkRange");
            screen.OnTyped(range, "999");
            r.Equal(30, (int)range.Option.Get(screen.model.Working), "typed value clamped to the limit");
            r.Check(screen.status.text.Contains("Restart"), "status names the restart", screen.status.text);
            screen.screen.Deactivate();
            yield return Kit.Frames(3);
            r.Check(OptionsScreen.current == null, "closed", "");
            r.Check(Same(path, original), "config.json unchanged after Cancel", "");
            r.Equal(remoteBefore, Options.Instance.RemoteWork, "running options unchanged after Cancel");

            // 6. Apply: a change that needs no restart is written and applied; no restart prompt.
            OptionsScreenHooks.Open();
            yield return Kit.Frames(5);
            screen = OptionsScreen.current;
            OptionEntry zoom = screen.model.AllOptions.First(o => o.Property.Name == "ZoomOutMax");
            float zoomBefore = Options.Instance.ZoomOutMax;
            zoom.SetNumber(screen.model.Working, zoomBefore == 120f ? 130 : 120);
            ClickDialogButton(screen.screen.gameObject, "apply");
            yield return Kit.Frames(3);
            r.Check(Options.Instance.ZoomOutMax != zoomBefore, "applied to Options.Instance", Options.Instance.ZoomOutMax.ToString());
            r.Check(!Same(path, original), "config.json written", "");
            r.Check(UnityEngine.Object.FindObjectsByType<ConfirmDialogScreen>(FindObjectsSortMode.None).Length == 0, "no restart prompt", "");

            // 7. Apply with a restart option: the PLib restart prompt appears (closed again with its cancel button).
            OptionsScreenHooks.Open();
            yield return Kit.Frames(5);
            screen = OptionsScreen.current;
            OptionEntry backwall = screen.model.AllOptions.First(o => o.Property.Name == "BuildableBackwall");
            backwall.Set(screen.model.Working, !backwall.GetBool(screen.model.Working));
            ClickDialogButton(screen.screen.gameObject, "apply");
            yield return Kit.Frames(3);
            ConfirmDialogScreen prompt = UnityEngine.Object.FindObjectsByType<ConfirmDialogScreen>(FindObjectsSortMode.None).FirstOrDefault();
            r.Check(prompt != null, "restart prompt shown", "");
            r.Info("prompt text: " + (prompt != null ? string.Join(" | ", Kit.Texts(prompt.gameObject)) : "-"));
            if (shots) yield return Kit.RealSeconds(15f);
            if (prompt != null) prompt.Deactivate();
            yield return Kit.Frames(2);

            // 8. Pause menu entry (in a colony only).
            if (Game.Instance != null && PauseScreen.Instance != null)
            {
                PauseScreen.Instance.ConfigureButtonInfos();
                r.Check(PauseScreen.Instance.buttons.Any(b => b.text == OptionsText.PauseMenuButton), "pause menu has the GravitasToolkit button", "");
                // At 100 % and 125 % UI scale (KCanvasScaler.SetUserScale, as the Graphics options do, without saving it).
                KCanvasScaler[] scalers = UnityEngine.Object.FindObjectsByType<KCanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                float[] userScales = scalers.Select(c => c.GetUserScale()).ToArray();
                foreach (float scale in new[] { 1f, 1.25f })
                {
                    foreach (KCanvasScaler scaler in scalers) scaler.SetUserScale(scale);
                    ScreenResize.Instance.TriggerResize();
                    yield return Kit.Frames(3);
                    r.Info("UI scale " + scale);
                    yield return OverPauseMenu(r, shots);
                }
                for (int i = 0; i < scalers.Length; i++) scalers[i].SetUserScale(userScales[i]);
                ScreenResize.Instance.TriggerResize();
            }

            // 9. Fallback: the model throws, PLib's dialog opens instead and a warning is logged.
            Harmony harmony = new Harmony("OniTests.OptionsScreenFallback");
            harmony.Patch(AccessTools.Method(typeof(OptionsModel), nameof(OptionsModel.Load)), prefix: new HarmonyMethod(typeof(OptionsScreenTest), nameof(Throw)));
            OptionsScreenHooks.Open();
            yield return Kit.Frames(5);
            harmony.UnpatchAll("OniTests.OptionsScreenFallback");
            GameObject plib = GameObject.Find("ModOptions");
            r.Check(plib != null && OptionsScreen.current == null, "PLib dialog shown when the screen cannot be built", "");
            if (plib != null && plib.TryGetComponent(out KScreen plibScreen)) plibScreen.Deactivate();
            yield return Kit.Frames(2);

            // 10. All / On / Off / Edited: what each lists, counts, search, edits that move nothing, saved at once.
            yield return Filters(r, path);

            Restore(path, original, r);
            r.Summary();
        }

        private static IEnumerator Filters(Report r, string path)
        {
            OptionsScreenHooks.Open();
            yield return Kit.Frames(5);
            OptionsScreen screen = OptionsScreen.current;
            if (!r.Require(screen != null, "screen open for the filters", ""))
            {
                yield break;
            }
            Options working = screen.model.Working;
            r.Check(screen.tabs.All(t => t.IsAll || t.Cards.Count > 0) && screen.tabs.Count(t => t.IsAll) == 1, "tabs: All features and categories only", "");
            RectTransform filterRow = (RectTransform)screen.filterButtons[0].transform.parent;
            Vector3[] corners = new Vector3[4];
            filterRow.GetWorldCorners(corners);
            float filterRight = corners[2].x;
            ((RectTransform)screen.cardScroll.transform).GetWorldCorners(corners);
            float scale = filterRow.lossyScale.x;
            r.Check(Mathf.Abs(filterRight - corners[2].x) / scale <= 2f, "filter buttons end where the card list ends", (filterRight - corners[2].x) / scale + " units");

            screen.SelectTab(screen.tabs[0]);
            foreach (OptionsListFilter f in new[] { OptionsListFilter.All, OptionsListFilter.On, OptionsListFilter.Off, OptionsListFilter.Edited })
            {
                screen.SetFilter(f);
                yield return Kit.Frames(2);
                List<FeatureEntry> want = screen.cards.Select(c => c.Entry).Where(e => f == OptionsListFilter.All
                    || (f == OptionsListFilter.On && e.IsWanted(working)) || (f == OptionsListFilter.Off && !e.IsWanted(working))
                    || (f == OptionsListFilter.Edited && e.IsChanged(working))).ToList();
                List<FeatureEntry> shown = screen.cards.Where(c => c.Root.activeSelf).Select(c => c.Entry).ToList();
                r.Check(want.Count == shown.Count && want.All(shown.Contains), f + " lists the right cards", shown.Count + " of " + want.Count);
                r.Check(screen.filterLabels[(int)f].text.Contains(want.Count.ToString()), f + " button counts " + want.Count, screen.filterLabels[(int)f].text);
                r.Check(screen.emptyNote.activeSelf == (want.Count == 0), f + " empty note only when nothing is listed", "");
                r.Equal(f, Options.Instance.OptionsShowFilter, f + " saved in the running options");
                Options onDisk = POptions.ReadSettings(path, typeof(Options)) as Options;
                r.Equal(f, onDisk?.OptionsShowFilter ?? OptionsListFilter.All, f + " written to config.json at once");
            }

            // A card edited while listed stays until the list is filtered again; the counts follow at once.
            screen.SetFilter(OptionsListFilter.On);
            OptionsScreen.Card edited = screen.cards.First(c => c.Root.activeSelf && c.Entry.Master != null && !c.Entry.IsChanged(working));
            string onBefore = screen.filterLabels[(int)OptionsListFilter.On].text;
            edited.Entry.Master.Set(working, false);
            screen.OnValueChanged(edited, edited.Entry.Master);
            yield return Kit.Frames(2);
            r.Check(edited.Root.activeSelf, "a card turned off under On stays listed", edited.Entry.Id);
            r.Check(screen.filterLabels[(int)OptionsListFilter.On].text != onBefore, "On count follows the edit", onBefore + " -> " + screen.filterLabels[(int)OptionsListFilter.On].text);
            screen.SetFilter(OptionsListFilter.On);
            r.Check(!edited.Root.activeSelf, "and leaves when the list is filtered again", "");
            screen.SetFilter(OptionsListFilter.Edited);
            r.Check(edited.Root.activeSelf, "Edited lists the card just changed", "");
            edited.Entry.Master.Set(working, true);
            screen.OnValueChanged(edited, edited.Entry.Master);
            r.Check(edited.Root.activeSelf, "a card set back to its default stays listed under Edited", "");

            // Inside a tab and with search.
            OptionsScreen.Tab allOnTab = screen.tabs.FirstOrDefault(t => !t.IsAll && t.Cards.All(c => c.Entry.IsWanted(working)));
            if (allOnTab != null)
            {
                screen.SetFilter(OptionsListFilter.Off);
                screen.SelectTab(allOnTab);
                yield return Kit.Frames(2);
                r.Check(screen.emptyNote.activeSelf && screen.emptyText.text == OptionsText.EmptyAllOn, "Off in a tab with every feature on says so", allOnTab.Name + ": " + screen.emptyText.text);
            }
            OptionsScreen.Tab category = screen.tabs.First(t => !t.IsAll && t.Cards.Any(c => c.Entry.IsWanted(working)));
            screen.SetFilter(OptionsListFilter.On);
            screen.SelectTab(category);
            yield return Kit.Frames(2);
            r.Check(screen.cards.Where(c => c.Root.activeSelf).All(c => c.Entry.Category == category.Category && c.Entry.IsWanted(working)), "On inside a tab: only its features that are on", category.Name);
            screen.search.text = "dupli";
            yield return Kit.Frames(2);
            List<OptionsScreen.Card> found = screen.cards.Where(c => c.Entry.SearchText.Contains("dupli")).ToList();
            List<OptionsScreen.Card> listed = screen.cards.Where(c => c.Root.activeSelf).ToList();
            r.Check(listed.Count == found.Count(c => c.Entry.IsWanted(working)) && listed.All(found.Contains), "search and On together, from every tab", listed.Count + " of " + found.Count);
            r.Check(listed.Count == found.Count || screen.heading.text.Contains(" of "), "heading says how many of the found are listed", screen.heading.text);
            screen.search.text = string.Empty;
            yield return Kit.Frames(2);

            // Remembered: the next window opens on the last choice, after Cancel too.
            screen.SetFilter(OptionsListFilter.Edited);
            screen.screen.Deactivate();
            yield return Kit.Frames(3);
            OptionsScreenHooks.Open();
            yield return Kit.Frames(5);
            screen = OptionsScreen.current;
            r.Equal(OptionsListFilter.Edited, screen.filter, "the window reopens on the saved filter");
            r.Check(screen.cards.Where(c => c.Root.activeSelf).All(c => c.Entry.IsChanged(screen.model.Working)), "and lists with it", "");
            screen.SetFilter(OptionsListFilter.All);
            screen.screen.Deactivate();
            yield return Kit.Frames(3);
        }

        /// <summary>
        /// Opened from the pause menu, the window is on top (a raycast at its centre hits it) and the pause menu hides as for
        /// the game's own Options screen; Escape and Cancel close it back to a usable pause menu; Escape then closes that.
        /// </summary>
        private static IEnumerator OverPauseMenu(Report r, bool shots)
        {
            PauseScreen pause = PauseScreen.Instance;
            pause.Show(true);
            yield return Kit.Frames(5);
            // The pause menu sits under a canvas of its own with a higher sorting order than PDialog's default parent: a
            // window put there draws under the pause menu whatever its KScreen sort key (which orders input only).
            Canvas defaultCanvas = PDialogParentCanvas();
            Canvas pauseCanvas = pause.GetComponentInParent<Canvas>(true);
            r.Info("pause menu under " + pauseCanvas.name + " (sorting order " + pauseCanvas.sortingOrder + "), PDialog's default parent "
                + (defaultCanvas != null ? defaultCanvas.name + " (sorting order " + defaultCanvas.sortingOrder + ")" : "-"));
            KButtonMenu.ButtonInfo ours = pause.buttons.FirstOrDefault(b => b.text == OptionsText.PauseMenuButton);
            foreach (string closeWith in new[] { "Escape", "cancel" })
            {
                if (!r.Require(ours != null && pause.gameObject.activeSelf, "pause menu shown with our button (" + closeWith + ")", ""))
                {
                    yield break;
                }
                ours.onClick();
                yield return Kit.Frames(5);
                OptionsScreen screen = OptionsScreen.current;
                if (!r.Require(screen != null && screen.screen != null, "opened from the pause menu (" + closeWith + ")", ""))
                {
                    yield break;
                }
                GameObject window = screen.screen.gameObject;
                r.Check(window.transform.parent == pause.transform.parent, "window beside the pause menu, as the game's Options", window.transform.parent?.name);
                r.Check(pause.panelRoot.transform.localScale == Vector3.zero, "pause menu panel hidden while ours is open", pause.panelRoot.transform.localScale.ToString());
                GameObject hit = TopAt((RectTransform)window.transform);
                r.Check(hit != null && hit.transform.IsChildOf(window.transform), "raycast at the window's centre hits it", hit != null ? PathOf(hit) : "nothing");
                r.Check(KScreenManager.Instance.screenStack.LastOrDefault() == screen.screen, "ours tops the screen stack (gets keys first)", "");
                if (shots) yield return Kit.RealSeconds(15f);
                if (closeWith == "Escape")
                {
                    yield return PressFocused("Escape");
                }
                else
                {
                    ClickDialogButton(window, closeWith);
                }
                yield return Kit.Frames(5);
                r.Check(OptionsScreen.current == null, "closed with " + closeWith, "");
                r.Check(pause.gameObject.activeSelf, "pause menu still open after " + closeWith, "");
                r.Check(pause.panelRoot.transform.localScale == Vector3.one, "pause menu panel shown again after " + closeWith, pause.panelRoot.transform.localScale.ToString());
                r.Check(pause.childDialog == null, "pause menu has no child left after " + closeWith, "");
                GameObject pauseHit = TopAt((RectTransform)pause.panelRoot.transform);
                r.Check(pauseHit != null && pauseHit.transform.IsChildOf(pause.transform), "raycast at the pause menu hits it after " + closeWith, pauseHit != null ? PathOf(pauseHit) : "nothing");
            }
            yield return PressFocused("Escape");
            yield return Kit.Frames(5);
            r.Check(!pause.gameObject.activeSelf, "Escape then closes the pause menu", "");
            if (pause.gameObject.activeSelf) pause.Show(false);
        }

        /// <summary>
        /// Kit.PressKey with KInputManager told it has focus from the first frame: the harness forces focus only from
        /// its own Update, after the game's input has read the frame the key went down, so an unfocused game misses it.
        /// </summary>
        private static IEnumerator PressFocused(string key)
        {
            bool had = KInputManager.hasFocus;
            KInputManager.hasFocus = true;
            yield return Kit.Frames(1);
            yield return Kit.PressKey(key);
            yield return Kit.Frames(2);
            KInputManager.hasFocus = had;
        }

        private static string PathOf(GameObject go)
        {
            string path = go.name;
            for (Transform t = go.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            return path;
        }

        private static Canvas PDialogParentCanvas()
        {
            GameObject parent = PeterHan.PLib.UI.PDialog.GetParentObject();
            return parent != null ? parent.GetComponentInParent<Canvas>(true) : null;
        }

        /// <summary>The topmost UI object under the centre of a rectangle, as the EventSystem sees it.</summary>
        private static GameObject TopAt(RectTransform rect)
        {
            Canvas root = rect.GetComponentInParent<Canvas>(true).rootCanvas;
            Camera camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            List<RaycastResult> results = new List<RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = point }, results);
            return results.Count > 0 ? results[0].gameObject : null;
        }

        private static bool Throw() => throw new InvalidOperationException("test: forced failure");

        /// <summary>Presses a PDialog button the way a click does (PDialogComp.DoButton), so DialogClosed gets its key.</summary>
        private static void ClickDialogButton(GameObject dialog, string key)
        {
            GameObject button = dialog.GetComponentsInChildren<KButton>(true).Select(b => b.gameObject).First(g => g.name == key);
            Component comp = dialog.GetComponents<KScreen>().First(c => c.GetType().Name == "PDialogComp");
            comp.GetType().GetMethod("DoButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(comp, new object[] { button });
        }

        private static bool Same(string path, byte[] original)
        {
            byte[] now = File.Exists(path) ? File.ReadAllBytes(path) : null;
            return original == null ? now == null : now != null && now.SequenceEqual(original);
        }

        private static void Restore(string path, byte[] original, Report r)
        {
            if (original != null)
            {
                File.WriteAllBytes(path, original);
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }
            Options restored = POptions.ReadSettings(path, typeof(Options)) as Options ?? new Options();
            ((IOptions)restored).OnOptionsChanged();
            r.Check(Same(path, original), "config.json restored", "");
        }
    }
}
