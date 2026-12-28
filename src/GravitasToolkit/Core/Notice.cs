using System;
using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// A panel that comes in by itself, stays some seconds and leaves (an achievement, a finished research): the queue and the
    /// clock, in real seconds. One at a time, the others wait; each stays less when many wait. The mouse over it stops the clock.
    /// A panel is built when its turn comes and destroyed when it leaves, so a theme, scale or interface change never leaves a
    /// stale one. It ticks only while there is something to show.
    /// </summary>
    internal abstract class Notice<T>
    {
        private const float InSeconds = 0.32f;
        private const float OutSeconds = 0.24f;
        private const float ShortHoldSeconds = 3f;
        private const int ShortHoldQueue = 4;
        private const float AfterHoverSeconds = 1.5f;

        private enum Phase
        {
            None,
            In,
            Hold,
            Out,
        }

        private readonly List<T> queue = new List<T>();
        private Phase phase;
        private float phaseTime;
        private float holdLeft;
        private float holdTotal;
        /// <summary>What the first in the queue had left when it had to step aside; 0: it was not shown yet.</summary>
        private float kept;
        private bool hovered;
        private bool ticking;

        /// <summary>What the panel on the screen is about.</summary>
        protected T Shown { get; private set; }

        /// <summary>For the log.</summary>
        protected abstract string Name { get; }

        protected abstract float HoldSeconds { get; }

        /// <summary>The panel on the screen; null when its canvas went.</summary>
        protected abstract RectTransform Panel { get; }

        /// <summary>None may come in now.</summary>
        protected abstract bool Held { get; }

        /// <summary>The one on the screen is in the way: it leaves at once and comes back when none is <see cref="Held"/>.</summary>
        protected virtual bool InTheWay => false;

        protected abstract bool Same(T a, T b);

        /// <summary>Builds the panel, out of sight; false when there is nothing to show for it.</summary>
        protected abstract bool Build(T next);

        /// <summary>Destroys what <see cref="Build"/> made.</summary>
        protected abstract void Destroy();

        /// <summary>Each frame: how far in it is (0 out of sight, 1 in place) and the share of its time left.</summary>
        protected abstract void Place(float shown, float left);

        protected virtual void Hover(bool over)
        {
        }

        /// <summary>Each frame: how many wait behind it.</summary>
        protected virtual void Waiting(int count)
        {
        }

        public int Count => queue.Count;

        /// <summary>It is in and may be clicked: not on its way out.</summary>
        protected bool Standing => phase == Phase.In || phase == Phase.Hold;

        /// <summary>Queues one, unless the same is shown or waits already.</summary>
        public void Add(T next)
        {
            if (phase != Phase.None && Same(Shown, next) || queue.Exists(waiting => Same(waiting, next)))
            {
                return;
            }
            queue.Add(next);
            SetTicking(true);
        }

        /// <summary>Drops those still waiting; the one on the screen stays.</summary>
        public void DropQueued(Predicate<T> which) => queue.RemoveAll(which);

        /// <summary>Drops everything (colony left, option off).</summary>
        public void Clear()
        {
            queue.Clear();
            kept = 0f;
            Leave();
            SetTicking(false);
        }

        /// <summary>The one on the screen goes back to the head of the queue, with the time it had left.</summary>
        protected void StepAside()
        {
            if (Standing)
            {
                queue.Insert(0, Shown);
                kept = Mathf.Max(holdLeft, AfterHoverSeconds);
            }
            Leave();
        }

        /// <summary>It leaves as if its time was over.</summary>
        protected void Dismiss()
        {
            if (Standing)
            {
                Enter(Phase.Out);
            }
        }

        /// <summary>It goes at once.</summary>
        protected void Leave()
        {
            if (phase != Phase.None)
            {
                phase = Phase.None;
                Destroy();
            }
        }

        private void SetTicking(bool want)
        {
            if (want == ticking)
            {
                return;
            }
            ticking = want;
            if (want)
            {
                Ticker.Update += Tick;
            }
            else
            {
                Ticker.Update -= Tick;
            }
        }

        private void Tick()
        {
            try
            {
                Step(Time.unscaledDeltaTime);
            }
            catch (Exception e)
            {
                Log.WarnOnce(Name, e);
                Clear();
            }
        }

        private void Step(float dt)
        {
            if (phase != Phase.None && Panel == null)
            {
                // Its canvas went (colony left, interface rebuilt).
                Leave();
            }
            if (phase != Phase.None && InTheWay)
            {
                StepAside();
            }
            if (phase == Phase.None)
            {
                if (queue.Count == 0)
                {
                    SetTicking(false);
                    return;
                }
                if (Held)
                {
                    return;
                }
                T next = queue[0];
                queue.RemoveAt(0);
                float left = kept;
                kept = 0f;
                Shown = next;
                Enter(Phase.In);
                if (!Build(next))
                {
                    phase = Phase.None;
                    return;
                }
                holdTotal = queue.Count >= ShortHoldQueue ? ShortHoldSeconds : HoldSeconds;
                holdLeft = left > 0f ? Mathf.Min(left, holdTotal) : holdTotal;
                hovered = false;
            }
            phaseTime += dt;
            switch (phase)
            {
                case Phase.In:
                    if (phaseTime >= InSeconds)
                    {
                        Enter(Phase.Hold);
                    }
                    break;
                case Phase.Hold:
                    bool over = UiKit.Contains(Panel, KInputManager.GetMousePos());
                    if (over != hovered)
                    {
                        hovered = over;
                        Hover(over);
                        if (!over)
                        {
                            holdLeft = Mathf.Max(holdLeft, AfterHoverSeconds);
                        }
                    }
                    if (!hovered)
                    {
                        holdLeft -= dt;
                    }
                    if (holdLeft <= 0f)
                    {
                        Enter(Phase.Out);
                    }
                    break;
                case Phase.Out:
                    if (phaseTime >= OutSeconds)
                    {
                        Leave();
                        return;
                    }
                    break;
            }
            Waiting(queue.Count);
            float left01 = phase == Phase.Out ? 0f : Mathf.Clamp01(holdLeft / holdTotal);
            Place(ShownShare(), left01);
        }

        private void Enter(Phase next)
        {
            phase = next;
            phaseTime = 0f;
        }

        /// <summary>Slows down as it arrives, speeds up as it leaves.</summary>
        private float ShownShare()
        {
            switch (phase)
            {
                case Phase.In:
                    float a = 1f - Mathf.Clamp01(phaseTime / InSeconds);
                    return 1f - a * a * a;
                case Phase.Out:
                    float b = Mathf.Clamp01(phaseTime / OutSeconds);
                    return 1f - b * b * b;
                default:
                    return 1f;
            }
        }
    }
}
