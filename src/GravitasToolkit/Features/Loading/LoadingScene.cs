using System;
using System.Collections.Generic;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.Loading
{
    /// <summary>
    /// What the loading window shows: the picture that was on screen when the load began, the rotating
    /// lines, a progress bar, and one Duplicant with a few toys. The player can pick up and throw the
    /// Duplicant and the toys, poke the Duplicant, and click the ground to call it over; left alone,
    /// it walks to a toy and kicks it. It stops and turns to the pointer when the pointer comes near,
    /// so it is easy to catch.
    /// Built on the main thread, then used only by the overlay thread, except for the volatile fields.
    /// </summary>
    internal sealed class LoadingScene : IOverlayScene
    {
        public static LocString Hint = "Grab the Duplicant with the mouse";

        private const float LineSeconds = 3.6f;
        private const float LineFadeSeconds = 0.3f;
        private const float HintDelay = 0.8f;
        private const float HintLongest = 25f;
        private const float MarkerSeconds = 0.5f;
        private const uint BarTrack = 0x50FFFFFF;
        private const uint BarFill = 0xFFC25A8A; // the pink of the game's buttons

        // Set before the thread starts.
        public Bitmap32 Background;
        public FontSnapshot Font;
        public List<string> Lines = new List<string>();
        /// <summary>The Duplicant to play with, or null for lines and bar only.</summary>
        public DupeArt Dupe;
        public Bitmap32[] Toys = new Bitmap32[0];
        /// <summary>Where the game's own "Loading..." text was, in window pixels: centre x, top y, text size, colour.</summary>
        public float TextCenterX, TextTop, TextSize;
        public uint TextColor = 0xFFFFFFFF;
        /// <summary>Whether to show <see cref="Hint"/> until the player first grabs something.</summary>
        public bool ShowHint = true;

        /// <summary>How long this load is expected to take; the main thread may refine it once it knows which save is loading.</summary>
        public volatile float ExpectedSeconds = 20f;
        /// <summary>Set when the load is over, so the bar runs to the end while the window fades.</summary>
        public volatile bool Finishing;
        /// <summary>Set by the scene once the player has picked something up.</summary>
        public volatile bool Grabbed;

        private readonly Random random = new Random();
        private readonly List<Toy> toys = new List<Toy>();
        private Actor actor;
        private float elapsed;
        private float shownProgress;
        private float floorY;
        private float gravity;
        private float hintAlpha;
        private float markerX = -1f, markerAge;

        public void Begin(Canvas canvas)
        {
            canvas.SetBackground(Background, 1f);
            canvas.RestoreAll();
            if (Dupe != null)
            {
                // A soft shadow rising from the bottom edge, so there is ground to stand on whatever the picture is.
                int band = canvas.Height / 7;
                for (int i = 0; i < band; i++)
                {
                    uint alpha = (uint)(150 * (i + 1) / band);
                    canvas.FillRect(0, canvas.Height - band + i, canvas.Width, canvas.Height - band + i + 1, alpha << 24);
                }
            }
            canvas.CommitToBackground();
            Background = null; // the canvas has its copy

            floorY = canvas.Height * 0.965f;
            gravity = canvas.Height * 2.4f;
            if (Dupe != null)
            {
                float height = canvas.Height * 0.19f;
                actor = new Actor(Dupe, height / Dupe.Height, canvas.Width * 0.5f, floorY, random);
                for (int i = 0; i < Toys.Length; i++)
                {
                    // Dropped in from above, spread across the screen, one after the other.
                    float x = canvas.Width * (0.2f + 0.6f * (i + 0.5f) / Toys.Length + 0.08f * (float)(random.NextDouble() - 0.5));
                    toys.Add(new Toy(Toys[i], height * 0.19f, x, -height * (0.5f + i)));
                }
            }
        }

        public void Frame(Canvas canvas, float dt, ref PointerState pointer)
        {
            elapsed += dt;
            canvas.RestoreLast();

            DrawLine(canvas);
            DrawBar(canvas, dt);
            pointer.Hand = false;
            if (actor != null)
            {
                try
                {
                    Play(canvas, dt, ref pointer);
                    DrawMarker(canvas, dt);
                    DrawHint(canvas, dt);
                    foreach (Toy toy in toys)
                    {
                        if (!toy.Held)
                        {
                            toy.Draw(canvas, floorY);
                        }
                    }
                    actor.Draw(canvas, Font, TextSize * 0.62f, floorY);
                    foreach (Toy toy in toys)
                    {
                        if (toy.Held)
                        {
                            toy.Draw(canvas, floorY); // what the player holds is in front
                        }
                    }
                }
                catch (Exception e)
                {
                    // The toy is extra: without it the lines and the bar carry on.
                    Log.WarnOnce("LoadingScene.Play", e);
                    actor = null;
                    toys.Clear();
                    pointer.Hand = false;
                    canvas.RestoreAll();
                }
            }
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

        /// <summary>Above the Duplicant's head height, until the player first picks something up.</summary>
        private void DrawHint(Canvas canvas, float dt)
        {
            bool wanted = ShowHint && !Grabbed && elapsed > HintDelay && elapsed < HintLongest;
            hintAlpha = Math.Max(0f, Math.Min(1f, hintAlpha + (wanted ? dt : -dt) * 2.5f));
            if (hintAlpha <= 0f || Font == null || !Font.CanDraw(Hint))
            {
                return;
            }
            float size = TextSize * 0.62f;
            float width = Font.Measure(Hint, size);
            float top = floorY - actor.Height * 1.75f - size;
            Font.Draw(canvas, Hint, (canvas.Width - width) * 0.5f, top, size, ((uint)(190 * hintAlpha) << 24) | 0xFFFFFF);
        }

        /// <summary>A flat ring on the ground where the player clicked, so every click shows.</summary>
        private void DrawMarker(Canvas canvas, float dt)
        {
            if (markerX < 0f)
            {
                return;
            }
            markerAge += dt;
            if (markerAge >= MarkerSeconds)
            {
                markerX = -1f;
                return;
            }
            float t = markerAge / MarkerSeconds;
            float half = actor.Height * (0.08f + 0.25f * t);
            float thick = Math.Max(4f, actor.Height * 0.035f);
            canvas.FillCapsule(markerX - half, floorY - thick * 0.5f, markerX + half, floorY + thick * 0.5f, ((uint)(170 * (1f - t)) << 24) | 0xFFFFFF);
        }

        private void Play(Canvas canvas, float dt, ref PointerState pointer)
        {
            if (pointer.Pressed)
            {
                // Toys are in front of the Duplicant, so they are tried first.
                Toy picked = null;
                for (int i = toys.Count - 1; i >= 0 && picked == null; i--)
                {
                    if (toys[i].Contains(pointer.X, pointer.Y))
                    {
                        picked = toys[i];
                    }
                }
                if (picked != null)
                {
                    picked.Grab(pointer.X, pointer.Y);
                    Grabbed = true;
                }
                else if (actor.Contains(pointer.X, pointer.Y))
                {
                    actor.Grab(pointer.X, pointer.Y);
                    Grabbed = true;
                }
                else
                {
                    markerX = Math.Max(0f, Math.Min(canvas.Width, pointer.X));
                    markerAge = 0f;
                    actor.Call(pointer.X); // a click on empty ground: come over
                }
            }
            bool holding = false;
            foreach (Toy toy in toys)
            {
                toy.Update(dt, ref pointer, canvas.Width, floorY, gravity);
                holding |= toy.Held;
            }
            actor.Update(dt, ref pointer, canvas.Width, floorY, gravity, toys);

            if (pointer.Inside || pointer.Down)
            {
                bool over = holding || actor.IsHeld || actor.Contains(pointer.X, pointer.Y);
                for (int i = 0; i < toys.Count && !over; i++)
                {
                    over = toys[i].Contains(pointer.X, pointer.Y);
                }
                pointer.Hand = over;
            }
        }

        /// <summary>A thing to kick and throw: a round body with the picture of one of the game's objects.</summary>
        private sealed class Toy
        {
            private readonly Bitmap32 image;
            private readonly float radius;
            private readonly float drawScale;
            private float angle;
            private float grabDx, grabDy;

            public float X, Y;      // centre
            public float Vx, Vy;
            public bool Held;

            public Toy(Bitmap32 image, float radius, float x, float y)
            {
                this.image = image;
                this.radius = radius;
                drawScale = 2f * radius / Math.Max(image.Width, image.Height);
                X = x;
                Y = y;
            }

            public float Radius => radius;
            public float Speed => (float)Math.Sqrt(Vx * Vx + Vy * Vy);

            public bool Contains(int px, int py)
            {
                float dx = px - X, dy = py - Y;
                return dx * dx + dy * dy < radius * radius * 2.5f; // generous: they are small and may be moving
            }

            /// <summary>Lying still on the ground, so the Duplicant can walk up to it.</summary>
            public bool Resting(float floorY)
            {
                return !Held && Y >= floorY - radius - 1f && Math.Abs(Vx) < radius && Math.Abs(Vy) < radius;
            }

            public void Grab(int px, int py)
            {
                Held = true;
                grabDx = X - px;
                grabDy = Y - py;
                Vx = 0f;
                Vy = 0f;
            }

            public void Update(float dt, ref PointerState pointer, int width, float floorY, float gravity)
            {
                if (dt <= 0f)
                {
                    return;
                }
                float ground = floorY - radius;
                if (Held)
                {
                    if (!pointer.Down)
                    {
                        Held = false;
                        Limit(gravity);
                    }
                    else
                    {
                        // Follow the pointer; remember a smoothed speed so letting go throws.
                        float nx = Math.Max(radius, Math.Min(width - radius, pointer.X + grabDx));
                        float ny = Math.Max(radius, Math.Min(pointer.Y + grabDy, ground));
                        Vx = Vx * 0.6f + (nx - X) / dt * 0.4f;
                        Vy = Vy * 0.6f + (ny - Y) / dt * 0.4f;
                        X = nx;
                        Y = ny;
                        return;
                    }
                }
                Vy += gravity * dt;
                X += Vx * dt;
                Y += Vy * dt;
                if (X < radius)
                {
                    X = radius;
                    Vx = Math.Abs(Vx) * 0.6f;
                }
                else if (X > width - radius)
                {
                    X = width - radius;
                    Vx = -Math.Abs(Vx) * 0.6f;
                }
                if (Y < radius && Vy < 0f)
                {
                    Y = radius;
                    Vy = -Vy * 0.5f; // off the top edge
                }
                if (Y >= ground)
                {
                    Y = ground;
                    if (Vy > gravity * 0.08f)
                    {
                        Vy = -Vy * 0.5f;
                        Vx *= 0.85f;
                    }
                    else
                    {
                        Vy = 0f;
                        Vx -= Vx * Math.Min(1f, 2f * dt); // rolls to a stop
                    }
                }
                angle += Vx / radius * dt; // turns as if it rolled, in the air too
            }

            /// <summary>A flick of the mouse must not send it through a wall in one frame.</summary>
            private void Limit(float gravity)
            {
                float max = gravity * 1.2f;
                Vx = Math.Max(-max, Math.Min(max, Vx));
                Vy = Math.Max(-max, Math.Min(max, Vy));
            }

            public void Draw(Canvas canvas, float floorY)
            {
                float lift = Math.Max(0f, Math.Min(1f, (floorY - radius - Y) / (radius * 12f)));
                float shadow = radius * 1.6f * (1f - 0.6f * lift);
                canvas.FillCapsule(X - shadow * 0.5f, floorY - 2f, X + shadow * 0.5f, floorY + 2f, (uint)(90 * (1f - 0.6f * lift)) << 24);

                float cos = (float)Math.Cos(angle) * drawScale, sin = (float)Math.Sin(angle) * drawScale;
                float halfW = image.Width * 0.5f, halfH = image.Height * 0.5f;
                canvas.DrawImage(image, 0, 0, image.Width, image.Height, cos, -sin, sin, cos,
                    X - (cos * halfW - sin * halfH), Y - (sin * halfW + cos * halfH), 0xFFFFFFFF);
            }
        }

        /// <summary>The Duplicant.</summary>
        private sealed class Actor
        {
            private enum State { Idle, Walk, Held, Air, Emote }

            /// <summary>A press and release this quick, without dragging, is a poke rather than a throw.</summary>
            private const float PokeSeconds = 0.3f;

            private readonly DupeArt art;
            private readonly Random random;
            private readonly float scale;
            private readonly float height;   // on screen, in pixels
            private State state = State.Idle;
            private DupeArt.Clip clip;
            private float clipTime;
            private float x, y;              // feet
            private float vx, vy;
            private float angle, spin;
            private bool faceLeft;
            private float timer;             // until the next decision (Idle) or the end of the emote
            private float targetX;
            private bool called;             // walking (running) to where the player clicked
            private Toy goal;                // the toy being walked to, if any
            private float startleCooldown;
            private float grabDx, grabDy;    // from the pointer to the feet while held
            private float heldTime;
            private float pressX, pressY;
            private bool dragged;
            private bool poked;              // cheer on landing
            private float impact;            // fastest landing speed of this flight
            private bool greeted;

            public Actor(DupeArt art, float scale, float x, float y, Random random)
            {
                this.art = art;
                this.scale = scale;
                this.x = x;
                this.y = y;
                this.random = random;
                height = art.Height * scale;
                SetState(State.Idle);
                timer = 0.6f; // a wave at the player first, so they see there is someone to play with
            }

            public float Height => height;
            public bool IsHeld => state == State.Held;

            /// <summary>Generous: the sprite is small and often moving.</summary>
            public bool Contains(int px, int py)
            {
                return px > x - height * 0.45f && px < x + height * 0.45f && py > y - height * 1.15f && py < y + height * 0.12f;
            }

            /// <summary>Close enough that the Duplicant stops to look at the pointer.</summary>
            private bool Near(int px, int py)
            {
                return px > x - height * 0.9f && px < x + height * 0.9f && py > y - height * 1.7f && py < y + height * 0.4f;
            }

            public void Grab(int px, int py)
            {
                grabDx = x - px;
                grabDy = y - py;
                pressX = px;
                pressY = py;
                heldTime = 0f;
                dragged = false;
                vx = 0f;
                vy = 0f;
                SetState(State.Held);
            }

            public void Call(float px)
            {
                if (state == State.Idle || state == State.Walk || state == State.Emote)
                {
                    goal = null;
                    targetX = px;
                    SetState(State.Walk);
                    called = true;
                }
            }

            private void SetState(State next)
            {
                state = next;
                clipTime = 0f;
                called = false;
                switch (next)
                {
                    case State.Idle:
                        clip = art.Idle;
                        timer = 0.8f + 2.2f * (float)random.NextDouble();
                        angle = 0f;
                        goal = null;
                        break;
                    case State.Walk:
                        clip = art.Walk ?? art.Idle;
                        break;
                    case State.Held:
                    case State.Air:
                        clip = art.Fall ?? art.Idle;
                        goal = null;
                        break;
                }
            }

            private void Emote(DupeArt.Clip emote, float seconds)
            {
                if (emote == null || seconds <= 0f)
                {
                    SetState(State.Idle);
                    return;
                }
                state = State.Emote;
                clip = emote;
                clipTime = 0f;
                timer = seconds;
                goal = null;
                called = false;
                angle = 0f;
            }

            public void Update(float dt, ref PointerState pointer, int width, float floorY, float gravity, List<Toy> toys)
            {
                clipTime += called ? dt * 1.6f : dt;
                startleCooldown -= dt;
                float left = height * 0.4f, right = width - height * 0.4f;
                bool onFeet = state == State.Idle || state == State.Walk || state == State.Emote;

                if (onFeet && startleCooldown <= 0f)
                {
                    // A toy thrown at the Duplicant bounces off, and gets a reaction.
                    foreach (Toy toy in toys)
                    {
                        if (!toy.Held && toy.Speed > height * 1.5f
                            && Math.Abs(toy.X - x) < height * 0.3f + toy.Radius && toy.Y > y - height - toy.Radius && toy.Y < y)
                        {
                            toy.Vx = -toy.Vx * 0.5f;
                            toy.Vy = -Math.Abs(toy.Vy) * 0.4f - height;
                            faceLeft = toy.X < x;
                            startleCooldown = 1.5f;
                            Emote(art.Shock ?? art.Cheer, art.Shock != null ? Math.Min(2.5f, art.Shock.Duration) : 1f);
                            break;
                        }
                    }
                }

                // The pointer close by: stop and look at it, so it is easy to catch.
                if (onFeet && pointer.Inside && !pointer.Down && Near(pointer.X, pointer.Y))
                {
                    if (state == State.Walk && !called)
                    {
                        SetState(State.Idle);
                    }
                    if (state != State.Walk)
                    {
                        faceLeft = pointer.X < x;
                    }
                }

                switch (state)
                {
                    case State.Idle:
                        timer -= dt;
                        if (timer <= 0f)
                        {
                            Decide(ref pointer, left, right, floorY, toys);
                        }
                        break;

                    case State.Walk:
                        if (goal != null)
                        {
                            if (!goal.Resting(floorY))
                            {
                                SetState(State.Idle); // someone took it, or it rolled away
                                break;
                            }
                            // Stop beside the toy, on the side the Duplicant comes from.
                            targetX = goal.X + (x < goal.X ? -1f : 1f) * (height * 0.22f + goal.Radius);
                        }
                        targetX = Math.Max(left, Math.Min(right, targetX));
                        float step = (called ? 620f : 380f) * scale * dt;
                        if (Math.Abs(targetX - x) <= step)
                        {
                            x = targetX;
                            if (goal != null)
                            {
                                Kick(goal);
                            }
                            else
                            {
                                SetState(State.Idle);
                            }
                        }
                        else
                        {
                            faceLeft = targetX < x;
                            x += faceLeft ? -step : step;
                        }
                        break;

                    case State.Emote:
                        timer -= dt;
                        if (timer <= 0f)
                        {
                            SetState(State.Idle);
                        }
                        break;

                    case State.Held:
                        heldTime += dt;
                        if (Math.Abs(pointer.X - pressX) + Math.Abs(pointer.Y - pressY) > height * 0.08f)
                        {
                            dragged = true;
                        }
                        if (!pointer.Down)
                        {
                            Release(gravity);
                            break;
                        }
                        if (dt > 0f)
                        {
                            float nx = Math.Max(left, Math.Min(right, pointer.X + grabDx));
                            float ny = Math.Max(height * 1.05f, Math.Min(pointer.Y + grabDy, floorY));
                            vx = vx * 0.6f + (nx - x) / dt * 0.4f;
                            vy = vy * 0.6f + (ny - y) / dt * 0.4f;
                            x = nx;
                            y = ny;
                            // Dangle against the direction of travel.
                            float lean = Math.Max(-0.6f, Math.Min(0.6f, -vx * 0.0006f));
                            angle += (lean - angle) * Math.Min(1f, dt * 10f);
                            if (Math.Abs(vx) > 40f)
                            {
                                faceLeft = vx < 0f;
                            }
                        }
                        break;

                    case State.Air:
                        vy += gravity * dt;
                        x += vx * dt;
                        y += vy * dt;
                        angle += spin * dt;
                        if (x < left)
                        {
                            x = left;
                            vx = Math.Abs(vx) * 0.5f;
                            spin = -spin * 0.5f;
                        }
                        else if (x > right)
                        {
                            x = right;
                            vx = -Math.Abs(vx) * 0.5f;
                            spin = -spin * 0.5f;
                        }
                        if (y < height * 1.05f && vy < 0f)
                        {
                            y = height * 1.05f; // head against the top edge
                            vy = -vy * 0.4f;
                        }
                        if (y >= floorY)
                        {
                            y = floorY;
                            impact = Math.Max(impact, vy);
                            if (vy > gravity * 0.35f)
                            {
                                // A hard landing bounces once or twice.
                                vy = -vy * 0.35f;
                                vx *= 0.6f;
                                spin *= 0.5f;
                            }
                            else
                            {
                                Land(gravity);
                            }
                        }
                        break;
                }
            }

            private void Release(float gravity)
            {
                if (!dragged && heldTime < PokeSeconds)
                {
                    // A click on the Duplicant: a little jump, and a cheer on landing.
                    vx = 0f;
                    vy = -height * 4.5f;
                    spin = 0f;
                    angle = 0f;
                    poked = true;
                }
                else
                {
                    float max = gravity * 1.2f;
                    vx = Math.Max(-max, Math.Min(max, vx));
                    vy = Math.Max(-max, Math.Min(max, vy));
                    spin = vx * 0.004f;
                    poked = false;
                }
                impact = 0f;
                SetState(State.Air);
            }

            private void Land(float gravity)
            {
                vx = 0f;
                vy = 0f;
                // Dropped from higher than about its own height: dizzy for a moment.
                bool hard = impact > (float)Math.Sqrt(2f * gravity * height * 1.3f);
                bool cheer = poked;
                poked = false;
                impact = 0f;
                if (hard && art.Shock != null)
                {
                    Emote(art.Shock, Math.Min(1.8f, art.Shock.Duration));
                }
                else if (cheer && art.Cheer != null)
                {
                    Emote(art.Cheer, 1.2f);
                }
                else
                {
                    SetState(State.Idle);
                    timer = 0.6f;
                }
            }

            /// <summary>Standing idle: what next? Mostly, go and kick a toy.</summary>
            private void Decide(ref PointerState pointer, float left, float right, float floorY, List<Toy> toys)
            {
                bool watched = pointer.Inside && !pointer.Down && Near(pointer.X, pointer.Y);
                if (!greeted || watched)
                {
                    // First thing, and whenever the pointer lingers close by: wave at the player.
                    greeted = true;
                    if (pointer.Inside)
                    {
                        faceLeft = pointer.X < x;
                    }
                    if (art.Wave != null && (watched ? random.Next(3) == 0 : true))
                    {
                        Emote(art.Wave, Math.Min(2.5f, art.Wave.Duration));
                    }
                    else
                    {
                        SetState(State.Idle);
                    }
                    return;
                }
                int choice = random.Next(10);
                if (choice < 6)
                {
                    // The nearest toy lying still, or a random one now and then.
                    Toy best = null;
                    foreach (Toy toy in toys)
                    {
                        if (toy.Resting(floorY) && (best == null || random.Next(4) == 0 || Math.Abs(toy.X - x) < Math.Abs(best.X - x)))
                        {
                            best = toy;
                        }
                    }
                    if (best != null)
                    {
                        SetState(State.Walk);
                        goal = best;
                        return;
                    }
                }
                if (choice < 8)
                {
                    // Wander; towards the pointer when there is one.
                    targetX = pointer.Inside && random.Next(2) == 0
                        ? pointer.X + (float)(random.NextDouble() - 0.5) * height
                        : left + (float)random.NextDouble() * (right - left);
                    SetState(State.Walk);
                }
                else if (choice < 9 && art.Wave != null)
                {
                    if (pointer.Inside)
                    {
                        faceLeft = pointer.X < x;
                    }
                    Emote(art.Wave, Math.Min(3f, art.Wave.Duration));
                }
                else
                {
                    SetState(State.Idle);
                }
            }

            private void Kick(Toy toy)
            {
                faceLeft = toy.X < x;
                float direction = faceLeft ? -1f : 1f;
                toy.Vx = direction * height * (1.2f + 1.6f * (float)random.NextDouble());
                toy.Vy = -height * (2.2f + 1.8f * (float)random.NextDouble());
                Emote(art.Cheer, 1.2f);
            }

            public void Draw(Canvas canvas, FontSnapshot font, float nameSize, float floorY)
            {
                // Shadow on the ground, smaller the higher the Duplicant is.
                float lift = Math.Max(0f, Math.Min(1f, (floorY - y) / (height * 3f)));
                float shadowWidth = height * 0.55f * (1f - 0.6f * lift);
                float shadowHeight = Math.Max(3f, height * 0.06f * (1f - 0.6f * lift));
                canvas.FillCapsule(x - shadowWidth * 0.5f, floorY - shadowHeight * 0.5f, x + shadowWidth * 0.5f, floorY + shadowHeight * 0.5f,
                    (uint)(110 * (1f - 0.6f * lift)) << 24);

                if (clip != null && clip.Frames.Length > 0)
                {
                    int frame = (int)(clipTime * clip.FrameRate) % clip.Frames.Length;
                    // Screen = position + rotation about the body's middle, of the flipped, scaled animation space.
                    float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                    float sx = faceLeft ? -scale : scale, sy = scale;
                    float pivotY = -height * 0.5f;
                    foreach (DupeArt.Part part in clip.Frames[frame])
                    {
                        float a00 = part.M00 * sx, a01 = part.M01 * sx, ax = part.Tx * sx;
                        float a10 = part.M10 * sy, a11 = part.M11 * sy, ay = part.Ty * sy - pivotY;
                        canvas.DrawImage(part.Image, 0, 0, part.Image.Width, part.Image.Height,
                            cos * a00 - sin * a10, cos * a01 - sin * a11,
                            sin * a00 + cos * a10, sin * a01 + cos * a11,
                            x + cos * ax - sin * ay, y + pivotY + sin * ax + cos * ay,
                            ((uint)part.Alpha << 24) | 0xFFFFFF);
                    }
                }

                if (font != null && !string.IsNullOrEmpty(art.Name) && font.CanDraw(art.Name))
                {
                    float width = font.Measure(art.Name, nameSize);
                    font.Draw(canvas, art.Name, x - width * 0.5f, y - height * 1.12f - nameSize, nameSize, 0xD0FFFFFF);
                }
            }
        }
    }
}
