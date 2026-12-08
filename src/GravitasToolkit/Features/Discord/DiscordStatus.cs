using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Discord
{
    /// <summary>
    /// Shows the colony in the player's Discord status (Rich Presence): colony name and cycle, Duplicant count and time
    /// played since the colony was loaded, each its own option; "In the main menu" outside a colony. Talks to the local
    /// Discord client through its IPC (<see cref="DiscordIpc"/>) from a background thread (<see cref="DiscordClient"/>).
    /// The activity is rebuilt only on a colony load, a new cycle, a Duplicant arriving or leaving, the main menu and
    /// an options change; the client sends only the latest, rate-limited. Without Discord nothing happens beyond one
    /// log line and a rare retry. Nothing is saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_display_screen_status|sprite:icon_category_misc",
        Summary = "Shows your colony in your Discord status, for your friends to see.",
        IdeaBy = "Pholith", IdeaMod = "Discord Rich Presence")]
    internal sealed class DiscordStatus : Feature
    {
        /// <summary>
        /// The Discord application whose name the status shows ("Playing ..."): the Application ID from Discord's
        /// developer portal. Public, not a secret. Empty: the feature does nothing.
        /// </summary>
        internal const string ApplicationId = "1578084466381819944";

        public static LocString InMainMenu = "In the main menu";
        public static LocString InColony = "In a colony";
        public static LocString ColonyName = "{0} colony";
        public static LocString Cycle = "Cycle {0}";
        public static LocString OneDuplicant = "1 Duplicant";
        public static LocString Duplicants = "{0} Duplicants";
        public static LocString Both = "{0} · {1}";

        private static DiscordStatus instance;
        private static readonly HashSet<string> reported = new HashSet<string>();

        private DiscordClient client;
        private long colonyStart;
        private GameClock hookedClock;
        private bool quitHooked;

        public DiscordStatus()
        {
            instance = this;
        }

        public override string Id => "DiscordStatus";

        public override string[] ConflictingMods => new[] { "DiscordRP" };

        public override bool IsWanted(Options options) => options.DiscordStatus;

        /// <summary>The client in use, for tests.</summary>
        internal static DiscordClient Client => instance?.client;

        /// <summary>The activity last handed to the client, for tests.</summary>
        internal static string LastActivity { get; private set; }

        /// <summary>How many times the activity was rebuilt, for tests.</summary>
        internal static int Builds { get; private set; }

        internal static bool IsConfigured
        {
            get
            {
                if (ApplicationId.Length == 0)
                {
                    return false;
                }
                foreach (char c in ApplicationId)
                {
                    if (c < '0' || c > '9')
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            Postfix(AccessTools.Method(typeof(MainMenu), nameof(MainMenu.OnSpawn)), nameof(MainMenu_OnSpawn_Postfix), "MainMenu.OnSpawn");
        }

        private static void Game_OnSpawn_Postfix()
        {
            instance.colonyStart = UnixNow();
            if (!instance.Active)
            {
                return;
            }
            try
            {
                instance.HookColony();
                instance.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DiscordStatus.Game", e);
            }
        }

        /// <summary>Listens to the colony's new cycles and Duplicant arrivals and departures, once per colony.</summary>
        private void HookColony()
        {
            GameClock clock = GameClock.Instance;
            if (clock == null || clock == hookedClock)
            {
                return;
            }
            hookedClock = clock;
            clock.Subscribe((int)GameHashes.NewDay, OnColonyChanged);
            // Components lists drop their listeners on every scene load.
            Components.LiveMinionIdentities.OnAdd += OnDuplicantChanged;
            Components.LiveMinionIdentities.OnRemove += OnDuplicantChanged;
        }

        private static void MainMenu_OnSpawn_Postfix()
        {
            try
            {
                instance.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DiscordStatus.MainMenu", e);
            }
        }

        private static void OnColonyChanged(object data)
        {
            try
            {
                instance.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DiscordStatus.Cycle", e);
            }
        }

        private static void OnDuplicantChanged(MinionIdentity identity)
        {
            try
            {
                instance.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DiscordStatus.Duplicants", e);
            }
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                HookColony();
                Refresh();
            }
            else
            {
                StopClient(0);
            }
        }

        public override void OnOptionsChanged()
        {
            Refresh();
        }

        /// <summary>Rebuilds the activity and hands it to the client, which sends it only if it changed.</summary>
        internal void Refresh()
        {
            if (!Active)
            {
                return;
            }
            if (!IsConfigured)
            {
                Report("config", "no Discord application id set (DiscordStatus.ApplicationId): the status stays off");
                return;
            }
            string activity = BuildActivity();
            if (activity == null)
            {
                return;
            }
            Builds++;
            LastActivity = activity;
            if (client == null)
            {
                client = new DiscordClient(ApplicationId, Environment.OSVersion.Platform == PlatformID.Win32NT,
                    System.Diagnostics.Process.GetCurrentProcess().Id);
                if (!quitHooked)
                {
                    quitHooked = true;
                    Application.quitting += () => instance.StopClient(1000);
                }
            }
            client.Show(activity);
        }

        /// <summary>Ends the connection; at quit, waits up to <paramref name="waitMs"/> for the CLOSE to go out.</summary>
        private void StopClient(int waitMs)
        {
            DiscordClient c = client;
            client = null;
            LastActivity = null;
            c?.Stop(waitMs);
        }

        /// <summary>The activity for where the player is now, or null while a scene loads.</summary>
        private string BuildActivity()
        {
            Options o = Options.Instance;
            if (Game.Instance != null && SaveGame.Instance != null && GameClock.Instance != null)
            {
                string details = o.DiscordStatusColony ? string.Format(ColonyName, SaveGame.Instance.BaseName) : null;
                string cycle = o.DiscordStatusColony ? string.Format(Cycle, GameUtil.GetCurrentCycle()) : null;
                string dupes = null;
                if (o.DiscordStatusDuplicants)
                {
                    int n = Components.LiveMinionIdentities.Count;
                    dupes = n == 1 ? (string)OneDuplicant : string.Format(Duplicants, n);
                }
                string state = cycle != null && dupes != null ? string.Format(Both, cycle, dupes) : cycle ?? dupes;
                if (details == null)
                {
                    details = InColony;
                }
                return ActivityJson(details, state, o.DiscordStatusTime ? colonyStart : 0);
            }
            if (MainMenu.Instance != null)
            {
                return ActivityJson(InMainMenu, null, 0);
            }
            return null;
        }

        /// <summary>Discord's activity object: two lines of 2 to 128 characters and the start of the elapsed time.</summary>
        internal static string ActivityJson(string details, string state, long startSeconds)
        {
            var b = new StringBuilder("{");
            bool first = true;
            AddLine(b, "details", details, ref first);
            AddLine(b, "state", state, ref first);
            if (startSeconds > 0)
            {
                b.Append(first ? "" : ",").Append("\"timestamps\":{\"start\":")
                    .Append(startSeconds.ToString(CultureInfo.InvariantCulture)).Append('}');
                first = false;
            }
            b.Append(first ? "" : ",").Append("\"instance\":false}");
            return b.ToString();
        }

        private static void AddLine(StringBuilder b, string key, string text, ref bool first)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            text = text.Trim();
            if (text.Length > 128)
            {
                text = text.Substring(0, 127) + "…";
            }
            while (text.Length < 2)
            {
                text += " ";
            }
            b.Append(first ? "" : ",").Append('"').Append(key).Append("\":").Append(JsonConvert.ToString(text));
            first = false;
        }

        private static long UnixNow() => System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        /// <summary>Logs a connection fact once per kind per session; called from the client's thread.</summary>
        internal static void Report(string kind, string message)
        {
            lock (reported)
            {
                if (!reported.Add(kind) && kind != "connected")
                {
                    return;
                }
            }
            Log.Info("Discord status: " + message);
        }
    }
}
