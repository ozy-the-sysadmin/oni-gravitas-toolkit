using System;
using System.Collections.Generic;

namespace GravitasToolkit.Features.Loading
{
    /// <summary>
    /// What the loading window shows: the picture that was on screen when the load began, the rotating
    /// lines and a progress bar.
    /// Built on the main thread, then used only by the overlay thread, except for the volatile fields.
    /// </summary>
    internal sealed class LoadingScene
    {
        private const float LineSeconds = 3.6f;
        private const float LineFadeSeconds = 0.3f;
        private const uint BarTrack = 0x50FFFFFF;
        private const uint BarFill = 0xFFC25A8A; // the pink of the game's buttons

        // Set before the thread starts.
        public Bitmap32 Background;
        public FontSnapshot Font;
        public List<string> Lines = new List<string>();
        /// <summary>Where the game's own "Loading..." text was, in window pixels: centre x, top y, text size, colour.</summary>
        public float TextCenterX, TextTop, TextSize;
        public uint TextColor = 0xFFFFFFFF;

        /// <summary>How long this load is expected to take; the main thread may refine it once it knows which save is loading.</summary>
        public volatile float ExpectedSeconds = 20f;
        /// <summary>Set when the load is over, so the bar runs to the end while the window fades.</summary>
        public volatile bool Finishing;

        private float elapsed;
        private float shownProgress;

        /// <summary>Once, on the overlay thread, before the window is shown: draws the fixed background.</summary>
        public void Begin(Canvas canvas)
        {
            canvas.SetBackground(Background, 1f);
            canvas.RestoreAll();
            Background = null; // the canvas has its copy
        }

        /// <summary>Once per frame on the overlay thread: restores and redraws whatever changed; the canvas tracks the dirty area.</summary>
        public void Frame(Canvas canvas, float dt)
        {
            elapsed += dt;
            canvas.RestoreLast();
            DrawLine(canvas);
            DrawBar(canvas, dt);
        }

        private void DrawLine(Canvas canvas)
        {
            if (Font == null || Lines.Count == 0)
            {
                return;
            }
            int index = (int)(elapsed / LineSeconds) % Lines.Count;
            float within = elapsed % LineSeconds;
            float fade = Math.Min(1f, Math.Min(within, LineSeconds - within) / LineFadeSeconds);
            string line = Lines[index];
            float width = Font.Measure(line, TextSize);
            float x = Math.Max(8f, Math.Min(canvas.Width - width - 8f, TextCenterX - width * 0.5f));
            uint alpha = (uint)((TextColor >> 24) * fade);
            Font.Draw(canvas, line, x, TextTop, TextSize, (alpha << 24) | (TextColor & 0xFFFFFF));
        }

        private void DrawBar(Canvas canvas, float dt)
        {
            // Time against the expected duration. Past 85 % it slows down instead of stopping, so a load
            // that takes longer than expected still creeps; when the load ends it runs to the end.
            float fraction = elapsed / Math.Max(1f, ExpectedSeconds);
            float target = fraction < 0.85f ? fraction : 0.85f + 0.14f * (1f - (float)Math.Exp(-(fraction - 0.85f) * 2.5f));
            if (Finishing)
            {
                shownProgress = Math.Min(1f, shownProgress + dt * 4f);
            }
            else if (target > shownProgress)
            {
                shownProgress = target;
            }

            float width = Math.Min(canvas.Width * 0.3f, TextSize * 16f);
            float height = Math.Max(6f, TextSize * 0.3f);
            float x0 = TextCenterX - width * 0.5f;
            float y0 = TextTop + TextSize * 1.7f;
            canvas.FillCapsule(x0, y0, x0 + width, y0 + height, BarTrack);
            canvas.FillCapsule(x0, y0, x0 + Math.Max(height, width * shownProgress), y0 + height, BarFill);
        }
    }
}
