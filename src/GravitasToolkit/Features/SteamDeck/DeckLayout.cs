using System;
using System.IO;
using GravitasToolkit.Core;
using PeterHan.PLib.Core;
using Steamworks;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The mod's own Steam Input layout for the Deck: Klei's, with L2 and R2 sending game actions instead of repeating B
    /// and A. The files ship in <c>steam_input\</c> next to the DLL: <c>deck_actions.vdf</c> (an Input Action Manifest with
    /// the game's action set and action names) and <c>deck_layout.vdf</c> (the Deck configuration; its groups 1 and 2 are
    /// the two triggers). Steam is pointed at them right after the game's SteamInput.Init, before the game asks for its
    /// action handles; Steam keeps that manifest for the rest of its own session (documentation/steam-deck.md, Layout).
    /// Glyphs and the Controls page read what the triggers are bound to, so they follow any layout.
    /// </summary>
    internal static class DeckLayout
    {
        private const string Folder = "steam_input";
        private const string Manifest = "deck_actions.vdf";

        /// <summary>Seconds between two attempts to read the action handles again, and attempts before giving up.</summary>
        private const float RetryEvery = 0.5f;
        private const int MaxRetries = 120;

        private static readonly EInputActionOrigin[] origins = new EInputActionOrigin[Steamworks.Constants.STEAM_INPUT_MAX_ORIGINS];
        private static bool asked;
        private static bool triggersRead;
        private static bool handlesChecked;
        private static int retries;
        private static float nextRetry;
        private static global::Action leftTrigger = global::Action.NumActions;
        private static global::Action rightTrigger = global::Action.NumActions;

        /// <summary>Steam accepted the mod's manifest this run.</summary>
        public static bool Applied { get; private set; }

        /// <summary>Called once Steam Input is initialised, before the game reads its action handles.</summary>
        public static void Apply(bool wanted)
        {
            if (asked)
            {
                return;
            }
            asked = true;
            if (!SteamDeck.OnDeck)
            {
                return;
            }
            if (!wanted)
            {
                Log.Info("Steam Deck layout: the game's own (Steam Deck controls are off).");
                return;
            }
            string dir = PUtil.GetModPath(typeof(DeckLayout).Assembly);
            string path = string.IsNullOrEmpty(dir) ? null : Path.Combine(Path.Combine(dir, Folder), Manifest);
            if (path == null || !File.Exists(path))
            {
                Log.Info("Steam Deck layout: the game's own (" + Manifest + " is missing).");
                return;
            }
            Applied = SteamInput.SetInputActionManifestFilePath(path);
            Log.Info(Applied
                ? "Steam Deck layout: the mod's, from " + path
                : "Steam Deck layout: the game's own (Steam refused " + path + ").");
        }

        /// <summary>
        /// Called before each SteamInputInterpreter.Update. Steam reloads its configuration for the game in the background
        /// after a new manifest, so the handles the game asked for right after it (in Precache) came back invalid and
        /// every controller action stayed dead ("No cached sticky mapping in GetActionSetHandle" in Steam's
        /// controller.txt). Until the handles are valid, asks Steam for them again by running Precache once more (its
        /// lookup tables are only filled once).
        /// </summary>
        public static void RecoverHandles(SteamInputInterpreter steam)
        {
            if (!Applied || handlesChecked || steam == null || !steam.Initialized || Time.unscaledTime < nextRetry)
            {
                return;
            }
            if (HandlesValid(steam))
            {
                handlesChecked = true;
                if (retries > 0)
                {
                    Log.Info("Steam Deck layout: action handles read again after " + retries + " attempt(s).");
                    Forget();
                }
                return;
            }
            if (retries >= MaxRetries)
            {
                handlesChecked = true;
                Log.Warn("Steam Deck layout: Steam gave no action handles; turn the Steam Deck option off and restart the Deck.");
                return;
            }
            retries++;
            nextRetry = Time.unscaledTime + RetryEvery;
            steam.Precache();
        }

        private static bool HandlesValid(SteamInputInterpreter steam)
        {
            var sets = steam.m_ActionSetHandles;
            var analog = steam.m_MainGameActionSetAnalogActionHandles;
            var digital = steam.m_MainGameActionSetDigitalActionHandles;
            if (sets == null || analog == null || digital == null || sets.Length == 0 || sets[0].m_InputActionSetHandle == 0)
            {
                return false;
            }
            foreach (var handle in analog)
            {
                if (handle.m_InputAnalogActionHandle == 0)
                {
                    return false;
                }
            }
            return digital.Length == 0 || digital[0].m_InputDigitalActionHandle != 0;
        }

        /// <summary>
        /// The game action the left or right trigger sends, other than A's and B's (Klei's layout makes the triggers a
        /// second A and B), or NumActions. Read from Steam once per <see cref="Forget"/>.
        /// </summary>
        public static global::Action TriggerAction(bool right)
        {
            if (!triggersRead)
            {
                triggersRead = true;
                ReadTriggers();
            }
            return right ? rightTrigger : leftTrigger;
        }

        /// <summary>
        /// The Deck trigger origin <paramref name="action"/> is bound to, or None: an action on a trigger and on a back
        /// button is shown with the trigger.
        /// </summary>
        public static EInputActionOrigin TriggerOrigin(global::Action action)
        {
            SteamInputInterpreter steam = KInputManager.steamInputInterpreter;
            if (steam == null || !steam.Initialized || steam.NumOfISteamInputs == 0
                || !steam.kleiActionToSteamDigitalActionLookup.TryGetValue(action, out var steamAction))
            {
                return EInputActionOrigin.k_EInputActionOrigin_None;
            }
            InputHandle_t pad = steam.m_InputHandles[steam.activeControllerIndex];
            if (SteamInput.GetInputTypeForHandle(pad) != ESteamInputType.k_ESteamInputType_SteamDeckController)
            {
                return EInputActionOrigin.k_EInputActionOrigin_None;
            }
            Array.Clear(origins, 0, origins.Length);
            int count = SteamInput.GetDigitalActionOrigins(pad, steam.m_ActionSetHandles[0],
                steam.m_MainGameActionSetDigitalActionHandles[(int)steamAction], origins);
            for (int i = 0; i < count && i < origins.Length; i++)
            {
                switch (origins[i])
                {
                    case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_L2:
                    case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_L2_SoftPull:
                    case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_R2:
                    case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_R2_SoftPull:
                        return origins[i];
                }
            }
            return EInputActionOrigin.k_EInputActionOrigin_None;
        }

        /// <summary>Forgets what the triggers send (another controller, a rebind, leaving the colony).</summary>
        public static void Forget()
        {
            triggersRead = false;
            leftTrigger = rightTrigger = global::Action.NumActions;
        }

        private static void ReadTriggers()
        {
            SteamInputInterpreter steam = KInputManager.steamInputInterpreter;
            if (steam == null || !steam.Initialized || steam.NumOfISteamInputs == 0)
            {
                return;
            }
            try
            {
                foreach (global::Action action in steam.kleiActionToSteamDigitalActionLookup.Keys)
                {
                    if (action == global::Action.MouseLeft || action == global::Action.MouseRight)
                    {
                        continue;
                    }
                    switch (TriggerOrigin(action))
                    {
                        case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_L2:
                        case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_L2_SoftPull:
                            if (leftTrigger == global::Action.NumActions)
                            {
                                leftTrigger = action;
                            }
                            break;
                        case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_R2:
                        case EInputActionOrigin.k_EInputActionOrigin_SteamDeck_R2_SoftPull:
                            if (rightTrigger == global::Action.NumActions)
                            {
                                rightTrigger = action;
                            }
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.DeckLayout.Triggers", e);
            }
        }
    }
}
