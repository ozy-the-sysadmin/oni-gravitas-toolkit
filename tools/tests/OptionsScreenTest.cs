// NEVER COMPILED (written 2026-11-20 while the game was in use elsewhere): expect small fixes on its first build.
// GravitasToolkit options screen (Core\OptionsScreen): model, window, search, edits, cancel/apply, pause-menu entry, fallback.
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
            r.Info("features without one on/off option: " + string.Join(",", masterless) + " (expected DupeGeneration, LoadingScreen, WasteNot)");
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

            Restore(path, original, r);
            r.Summary();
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
