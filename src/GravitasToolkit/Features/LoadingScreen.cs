using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Loading;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A livelier loading screen: lines about the Duplicants instead of "Loading...", and (on Windows)
    /// lines that change during the load, with a progress bar.
    ///
    /// The difficulty: the game loads a colony in one long stretch on its main thread. From the frame
    /// after "Loading..." appears until the colony is nearly ready, Unity neither draws nor reads
    /// input, so nothing made of Unity objects can move. Two levels, then:
    ///
    ///  - Everywhere: the game's own text is replaced by one line, chosen when the load begins.
    ///  - On Windows: a window that belongs to a thread of ours is laid exactly over the game window
    ///    (see NativeOverlay). It first shows a copy of what was on screen, so nothing appears to
    ///    change, and then animates on its own: the lines rotate and the bar advances. Everything it
    ///    draws was copied from the game beforehand (the screen, the font), because that thread may
    ///    not touch Unity.
    ///
    /// The bar cannot know real progress (there are no frames in which to measure any). It runs on
    /// time against how long the same save took last time, which the feature records after each load.
    ///
    /// Sequence, all on the main thread unless said otherwise:
    ///   LoadingOverlay.Load      -> choose lines, copy the font, hold the load back
    ///   end of the next frame    -> copy the screen, start the overlay thread, release the load once
    ///                               its window is up (or put the game's text back if it failed)
    ///   App.LoadScene / DoLoad   -> learn what is loading, refine the expected duration
    ///   every frame afterwards   -> once the game runs smoothly again, close the overlay
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:ONI_mini_logo", Title = "Loading screen", Summary = "Replaces the plain loading screen with lines about the colony's Duplicants and a progress bar.")]
    internal sealed class LoadingScreen : Feature
    {
        private const int LineCount = 14;
        /// <summary>Frames the load may be held back while the screen is copied and the window comes up, whatever happens.</summary>
        private const int MaxHoldFrames = 30;
        /// <summary>Of those, frames to wait for the window to appear before giving up on it.</summary>
        private const int MaxShowFrames = 20;
        /// <summary>A frame shorter than this counts as the game running normally.</summary>
        private const float SmoothFrameSeconds = 0.3f;
        private const int SmoothFramesToClose = 3;
        private const string BackendScene = "backend";

        private static LoadingScreen instance;

        private readonly System.Random random = new System.Random();

        // The load in progress.
        private NativeOverlay overlay;
        private LoadingScene scene;
        private bool holding;
        private int holdFrames;
        private int framesSinceRelease;
        private int smoothFrames;
        private float startTime;
        private float lastFrameTime;
        private string sceneRequested;
        private string saveFile;

        public LoadingScreen()
        {
            instance = this;
        }

        public override string Id => "LoadingScreen";

        public override bool IsWanted(Options options) => options.LoadingScreen;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(LoadingOverlay), nameof(LoadingOverlay.Load)),
                nameof(Load_Postfix), "LoadingOverlay.Load");
            Prefix(AccessTools.Method(typeof(LoadingOverlay), nameof(LoadingOverlay.Update)),
                nameof(Update_Prefix), "LoadingOverlay.Update");
            Postfix(AccessTools.Method(typeof(App), nameof(App.LoadScene)),
                nameof(LoadScene_Postfix), "App.LoadScene");
            Prefix(AccessTools.Method(typeof(LoadScreen), nameof(LoadScreen.DoLoad), new[] { typeof(string) }),
                nameof(DoLoad_Prefix), "LoadScreen.DoLoad");
            Ticker.Update += Watch;
        }

        private static void Load_Postfix()
        {
            try
            {
                if (instance.Active)
                {
                    instance.Begin();
                }
            }
            catch (Exception e)
            {
                instance.holding = false;
                Log.WarnOnce("LoadingScreen.Begin", e);
            }
        }

        /// <summary>Keeps the game from starting the load until the screen has been copied.</summary>
        private static bool Update_Prefix()
        {
            LoadingScreen self = instance;
            if (self.holding && ++self.holdFrames > MaxHoldFrames)
            {
                self.holding = false;
            }
            return !self.holding;
        }

        private static void LoadScene_Postfix(string scene_name)
        {
            try
            {
                LoadingScreen self = instance;
                self.sceneRequested = scene_name;
                if (self.scene != null && scene_name != BackendScene)
                {
                    // Back to the main menu and the like.
                    self.scene.ExpectedSeconds = self.Expected("scene:" + scene_name, 6f);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("LoadingScreen.LoadScene", e);
            }
        }

        private static void DoLoad_Prefix(string filename)
        {
            try
            {
                LoadingScreen self = instance;
                self.saveFile = filename;
                if (self.scene != null)
                {
                    self.scene.ExpectedSeconds = ExpectedForSave(filename, 25f);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("LoadingScreen.DoLoad", e);
            }
        }

        private void Begin()
        {
            if (overlay != null && !overlay.Finished)
            {
                return; // a load is already being shown
            }
            overlay = null;
            scene = null;
            sceneRequested = null;
            saveFile = null;

            LoadingOverlay screen = LoadingOverlay.instance;
            LocText text = screen == null ? null : screen.GetComponentInChildren<LocText>();
            if (text == null)
            {
                return;
            }
            List<string> lines = LoadingLines.Build(random, LoadingLines.FindPeople(), LineCount);

            // The fallback, and what the text measurements below are taken from.
            string fallback = lines[0];
            text.SetText(fallback);

            IntPtr window = IntPtr.Zero;
            if (Application.platform == RuntimePlatform.WindowsPlayer)
            {
                window = NativeOverlay.FindGameWindow();
            }
            if (window == IntPtr.Zero)
            {
                return; // one fixed line is all that can be done
            }

            // The game's font, with every character the lines need.
            FontSnapshot font = null;
            try
            {
                font = FontSnapshot.Capture(text.font, lines);
            }
            catch (Exception e)
            {
                Log.WarnOnce("LoadingScreen.Font", e);
            }
            if (font != null)
            {
                lines.RemoveAll(line => !font.CanDraw(line));
            }
            if (font == null || lines.Count == 0)
            {
                return; // nothing the window could add
            }
            LoadingScene next = new LoadingScene { Font = font, Lines = lines };
            MeasureText(text, next);
            // The window writes the lines itself; the game's text must not show through underneath.
            text.SetText(string.Empty);
            next.ExpectedSeconds = ExpectedForSave(SaveLoader.GetActiveSaveFilePath(), 25f);

            holding = true;
            holdFrames = 0;
            Ticker.Run(CaptureAndStart(window, next, text, fallback));
        }

        private IEnumerator CaptureAndStart(IntPtr window, LoadingScene next, LocText text, string fallback)
        {
            // One frame for the loading screen to be laid out with its new text, then wait until it is drawn.
            yield return null;
            yield return new WaitForEndOfFrame();
            NativeOverlay started = null;
            try
            {
                int width = Screen.width, height = Screen.height;
                Texture2D shot = new Texture2D(width, height, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                next.Background = TextureReader.ToBitmap(shot.GetPixels32(), width, height, true);
                UnityEngine.Object.Destroy(shot);

                started = new NativeOverlay(window, next);
                started.Start();
            }
            catch (Exception e)
            {
                Log.WarnOnce("LoadingScreen.Capture", e);
            }

            // Keep the load back until the window is on screen: once the load starts, the game cannot
            // draw again, so if the window fails, the game's own text must be put back while it still can.
            for (int i = 0; started != null && i < MaxShowFrames && !started.Shown && !started.Finished; i++)
            {
                yield return null;
            }
            if (started != null && started.Shown)
            {
                scene = next;
                overlay = started;
                startTime = Time.realtimeSinceStartup;
                lastFrameTime = startTime;
                framesSinceRelease = 0;
                smoothFrames = 0;
            }
            else
            {
                started?.Close();
                try
                {
                    if (text != null)
                    {
                        text.SetText(fallback);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("LoadingScreen.Fallback", e);
                }
                yield return null; // one frame to draw it
            }
            holding = false;
        }

        /// <summary>Where the game drew its loading text, so the window writes in the same place and size.</summary>
        private static void MeasureText(LocText text, LoadingScene target)
        {
            RectTransform rect = text.rectTransform;
            UnityEngine.Canvas canvas = text.canvas;
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

            text.ForceMeshUpdate();
            Bounds bounds = text.textBounds;
            Vector3 localTop, localBottom;
            if (bounds.size.y > 0.01f)
            {
                localTop = new Vector3(bounds.center.x, bounds.max.y);
                localBottom = new Vector3(bounds.center.x, bounds.min.y);
            }
            else
            {
                localTop = new Vector3(rect.rect.center.x, rect.rect.center.y + text.fontSize * 0.5f);
                localBottom = new Vector3(rect.rect.center.x, rect.rect.center.y - text.fontSize * 0.5f);
            }
            Vector2 top = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(localTop));
            Vector2 bottom = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(localBottom));
            float pixelsPerUnit = Mathf.Abs(top.y - bottom.y) / Mathf.Max(0.01f, Mathf.Abs(localTop.y - localBottom.y));

            float size = Mathf.Clamp(text.fontSize * pixelsPerUnit, Screen.height * 0.018f, Screen.height * 0.06f);
            float middle = Screen.height - (top.y + bottom.y) * 0.5f; // Unity's y points up, the window's down
            target.TextSize = size;
            target.TextCenterX = Mathf.Clamp(top.x, Screen.width * 0.2f, Screen.width * 0.8f);
            // Leave room below for the bar.
            target.TextTop = Mathf.Clamp(middle - size * 0.6f, Screen.height * 0.05f, Screen.height * 0.9f - size * 2.5f);
            Color32 colour = text.color;
            target.TextColor = ((uint)colour.a << 24) | ((uint)colour.r << 16) | ((uint)colour.g << 8) | colour.b;
        }

        /// <summary>Every frame: decide whether the load is over.</summary>
        private void Watch()
        {
            if (overlay == null)
            {
                return;
            }
            if (overlay.Finished)
            {
                overlay = null;
                scene = null;
                return;
            }
            if (holding)
            {
                return;
            }
            float now = Time.realtimeSinceStartup;
            float frameSeconds = now - lastFrameTime;
            lastFrameTime = now;
            framesSinceRelease++;

            bool ready;
            if (App.isLoading)
            {
                ready = false;
            }
            else if (sceneRequested == null)
            {
                // The game did not start a load after all (it asked a question first, for instance).
                ready = framesSinceRelease > 6;
            }
            else if (sceneRequested == BackendScene)
            {
                ready = Game.Instance != null && Game.Instance.isSpawned;
            }
            else
            {
                ready = true;
            }
            smoothFrames = ready && frameSeconds < SmoothFrameSeconds ? smoothFrames + 1 : 0;
            if (smoothFrames >= SmoothFramesToClose)
            {
                Finish(now - startTime);
            }
        }

        private void Finish(float seconds)
        {
            scene.Finishing = true;
            overlay.Close();
            // The thread fades the window out and ends by itself; stop watching it.
            overlay = null;
            scene = null;

            if (sceneRequested == null || seconds < 1f)
            {
                return;
            }
            try
            {
                string key;
                float value = seconds;
                if (sceneRequested == BackendScene)
                {
                    // A colony: its seconds per MB past the fixed start, so the next save of it (an autosave, a bigger
                    // file later on) is predicted from its own size.
                    string file = saveFile ?? SaveLoader.GetActiveSaveFilePath();
                    key = ColonyKey(file);
                    value = Math.Max(0f, seconds - FixedSeconds) / Math.Max(0.1f, Megabytes(file));
                }
                else
                {
                    key = "scene:" + sceneRequested;
                }
                if (string.IsNullOrEmpty(key))
                {
                    return;
                }
                Dictionary<string, float> history = Options.Instance.LoadSeconds;
                if (history.Count > 60 && !history.ContainsKey(key))
                {
                    history.Clear(); // old colonies pile up; start over rather than track ages
                }
                history[key] = value;
                POptions.WriteSettings(Options.Instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("LoadingScreen.Record", e);
            }
        }

        private float Expected(string key, float fallback)
        {
            if (!string.IsNullOrEmpty(key) && Options.Instance.LoadSeconds.TryGetValue(key, out float seconds) && seconds > 0f)
            {
                return seconds;
            }
            return fallback;
        }

        /// <summary>Seconds every load takes whatever the save's size.</summary>
        private const float FixedSeconds = 5f;

        /// <summary>
        /// The colony a save belongs to: its folder (the game keeps a colony's saves in one folder, its autosaves in
        /// an auto_save folder inside it). Old keys by file path are left unused.
        /// </summary>
        private static string ColonyKey(string file)
        {
            if (string.IsNullOrEmpty(file))
            {
                return null;
            }
            string folder = Path.GetDirectoryName(file);
            if (string.Equals(Path.GetFileName(folder), "auto_save", StringComparison.OrdinalIgnoreCase))
            {
                folder = Path.GetDirectoryName(folder);
            }
            return string.IsNullOrEmpty(folder) ? null : "colony:" + folder;
        }

        /// <summary>A save's expected load time: the colony's learned rate times this file's size, else a guess from the size.</summary>
        private static float ExpectedForSave(string file, float fallback)
        {
            string key = ColonyKey(file);
            float megabytes = Megabytes(file);
            if (megabytes <= 0f)
            {
                return fallback;
            }
            if (key != null && Options.Instance.LoadSeconds.TryGetValue(key, out float perMegabyte) && perMegabyte >= 0f)
            {
                return Mathf.Clamp(FixedSeconds + perMegabyte * megabytes, 1f, 600f);
            }
            return GuessFromSize(megabytes);
        }

        private static float Megabytes(string file)
        {
            try
            {
                return string.IsNullOrEmpty(file) ? 0f : new FileInfo(file).Length / (1024f * 1024f);
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        /// <summary>A first guess for a save never loaded before: bigger files take longer.</summary>
        private static float GuessFromSize(float megabytes)
        {
            return Mathf.Clamp(8f + megabytes * 1.5f, 8f, 180f);
        }
    }
}
