using System.Collections.Generic;
using GravitasToolkit.Core;
using PeterHan.PLib.Options;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The overlays and tools wheels' favourites (as many as the player marks; the defaults are six each), kept in the player's settings as comma-separated ids:
    /// overlay mode names (a modded overlay whose name is unknown: "#" and its hash) and the game's tool names. An id the
    /// game does not offer now stays in the list and still counts.
    /// </summary>
    internal static class DeckFavourites
    {
        private static readonly string[] OverlayDefaults = { "Power", "LiquidConduit", "GasConduit", "Oxygen", "Temperature", "Logic" };
        private static readonly string[] ToolDefaults = { "DigTool", "CancelTool", "DeconstructTool", "PrioritizeTool", "ClearTool", "MopTool" };

        /// <summary>The game's overlay mode names, by hash (the ids are hashed from them).</summary>
        private static readonly string[] KnownModes =
        {
            "Power", "LiquidConduit", "GasConduit", "SolidConveyor", "Oxygen", "Temperature", "Disease", "Logic", "Rooms", "Decor",
            "Light", "Crop", "HarvestWhenReady", "Suit", "TileMode", "Radiation", "ThermalConductivity", "HeatFlow", "Priorities",
            "PathProber", "Sound",
        };

        public static List<HashedString> Overlays()
        {
            List<HashedString> list = new List<HashedString>();
            foreach (string id in Split(Options.Instance.SteamDeckOverlayFavourites, OverlayDefaults))
            {
                list.Add(id.StartsWith("#", System.StringComparison.Ordinal) && int.TryParse(id.Substring(1), out int hash) ? new HashedString(hash) : new HashedString(id));
            }
            return list;
        }

        public static void SetOverlays(List<HashedString> modes)
        {
            List<string> ids = new List<string>(modes.Count);
            foreach (HashedString mode in modes)
            {
                ids.Add(ModeName(mode));
            }
            Options.Instance.SteamDeckOverlayFavourites = Join(ids);
        }

        public static List<string> Tools()
        {
            return Split(Options.Instance.SteamDeckToolFavourites, ToolDefaults);
        }

        public static void SetTools(List<string> names)
        {
            Options.Instance.SteamDeckToolFavourites = Join(names);
        }

        /// <summary>Writes the player's settings (once, when a wheel whose favourites changed closes).</summary>
        public static void Save()
        {
            try
            {
                POptions.WriteSettings(Options.Instance);
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.Favourites.Save", e);
            }
        }

        private static string ModeName(HashedString mode)
        {
            foreach (string name in KnownModes)
            {
                if (new HashedString(name) == mode)
                {
                    return name;
                }
            }
            return "#" + mode.HashValue;
        }

        /// <summary>The stored list; unset means the defaults (an empty list once the player removed them all is stored as "-").</summary>
        private static List<string> Split(string stored, string[] defaults)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(stored))
            {
                list.AddRange(defaults);
                return list;
            }
            foreach (string part in stored.Split(','))
            {
                string id = part.Trim();
                if (id.Length > 0 && id != "-" && !list.Contains(id))
                {
                    list.Add(id);
                }
            }
            return list;
        }

        /// <summary>The stored form of a list (none left: "-", so the defaults do not come back).</summary>
        public static string Join(List<string> ids)
        {
            return ids.Count == 0 ? "-" : string.Join(",", ids.ToArray());
        }
    }
}
