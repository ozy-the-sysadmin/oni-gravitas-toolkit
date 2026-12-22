using System;
using GravitasToolkit.Core;
using Steamworks;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Short pulses in the hands (the vibration option): a tick when a wheel moves to another slot, a firm pulse when a
    /// list or a hold of B reaches its end, a double pulse when a building cannot go where it is. Sent through Steam Input
    /// to every connected controller, only when something happens (never per frame); a pulse is stopped by
    /// <see cref="Update"/> a few frames later.
    /// </summary>
    internal static class DeckHaptics
    {
        private static readonly InputHandle_t[] handles = new InputHandle_t[16];
        private static float stopAt = -1f;
        private static float secondAt = -1f;
        private static ushort secondStrength;
        private static float lastDouble = -10f;

        private static bool Wanted
        {
            get
            {
                SteamInputInterpreter steam = KInputManager.steamInputInterpreter;
                return Options.Instance.SteamDeckHaptics && SteamDeck.Engaged && steam != null && steam.Initialized;
            }
        }

        /// <summary>A wheel moved to another slot.</summary>
        public static void Tick() => Pulse(9000, 0.035f);

        /// <summary>The end of a list, or a hold of B that went back more than one step.</summary>
        public static void Firm() => Pulse(30000, 0.08f);

        /// <summary>A building cannot go there (at most once a second).</summary>
        public static void Double()
        {
            if (Time.unscaledTime - lastDouble < 1f)
            {
                return;
            }
            lastDouble = Time.unscaledTime;
            if (Pulse(22000, 0.05f))
            {
                secondAt = Time.unscaledTime + 0.1f;
                secondStrength = 22000;
            }
        }

        private static float Factor
        {
            get
            {
                switch (Options.Instance.SteamDeckHapticsStrength)
                {
                    case DeckVibration.Light: return 0.5f;
                    case DeckVibration.Strong: return 2f;
                    default: return 1f;
                }
            }
        }

        private static bool Pulse(ushort strength, float seconds)
        {
            if (!Wanted)
            {
                return false;
            }
            Send(strength);
            stopAt = Time.unscaledTime + seconds;
            return true;
        }

        private static void Send(ushort strength)
        {
            strength = (ushort)Mathf.Min(strength * Factor, ushort.MaxValue);
            try
            {
                int count = SteamInput.GetConnectedControllers(handles);
                for (int i = 0; i < count; i++)
                {
                    SteamInput.TriggerVibration(handles[i], strength, strength);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Haptics", e);
            }
        }

        /// <summary>Once a frame: ends a pulse, sends a double pulse's second half.</summary>
        public static void Update()
        {
            float now = Time.unscaledTime;
            if (stopAt >= 0f && now >= stopAt)
            {
                stopAt = -1f;
                Send(0);
            }
            if (secondAt >= 0f && now >= secondAt && stopAt < 0f)
            {
                secondAt = -1f;
                Send(secondStrength);
                stopAt = now + 0.05f;
            }
        }
    }
}
