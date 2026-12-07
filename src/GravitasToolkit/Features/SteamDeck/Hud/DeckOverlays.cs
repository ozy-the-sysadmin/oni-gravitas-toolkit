using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// What the R4 tap does and what the Overlays and Tools buttons show: the overlay on before the current one (a tap
    /// swaps back to it), the last overlay (a tap brings it back when none is on), the names and icons of overlays and
    /// tools as the game's menus give them, and the tool last picked from the tools wheel.
    /// Kept for the session (after loading a save, the first tap turns on the first favourite overlay).
    /// </summary>
    internal static class DeckOverlays
    {
        private static HashedString current = HashedString.Invalid;
        private static HashedString previous = HashedString.Invalid;
        private static HashedString last = HashedString.Invalid;
        private static ToolMenu.ToolInfo lastTool;

        private static readonly Dictionary<HashedString, KeyValuePair<string, Sprite>> overlays = new Dictionary<HashedString, KeyValuePair<string, Sprite>>();
        private static readonly Dictionary<string, ToolMenu.ToolInfo> tools = new Dictionary<string, ToolMenu.ToolInfo>();

        public static bool Usable(HashedString mode) => mode.IsValid && mode != OverlayModes.None.ID;

        /// <summary>The overlay last on (none yet this session: the first favourite the game offers, else Power).</summary>
        public static HashedString Last => Usable(last) ? last : FirstFavourite();

        private static HashedString FirstFavourite()
        {
            Load();
            foreach (HashedString mode in DeckFavourites.Overlays())
            {
                if (overlays.ContainsKey(mode))
                {
                    return mode;
                }
            }
            return OverlayModes.Power.ID;
        }

        /// <summary>Follows overlay and tool changes (once a frame: two comparisons).</summary>
        public static void Tick()
        {
            HashedString mode = OverlayScreen.Instance != null ? OverlayScreen.Instance.mode : OverlayModes.None.ID;
            if (mode != current)
            {
                if (Usable(mode))
                {
                    if (Usable(current) && Known(current))
                    {
                        previous = current;
                    }
                    if (Known(mode))
                    {
                        last = mode;
                    }
                }
                current = mode;
            }
        }

        /// <summary>The R4 tap: brings back the last overlay, swaps to the one before, or turns it off.</summary>
        public static void Tap()
        {
            OverlayScreen screen = OverlayScreen.Instance;
            if (screen == null)
            {
                return;
            }
            screen.ToggleOverlay(TapTarget(screen.mode));
        }

        /// <summary>The overlay an R4 tap gives from <paramref name="mode"/> (None: it turns the overlay off).</summary>
        public static HashedString TapTarget(HashedString mode)
        {
            if (!Usable(mode))
            {
                return Usable(last) ? last : FirstFavourite();
            }
            return Usable(previous) && previous != mode ? previous : OverlayModes.None.ID;
        }

        /// <summary>Where the next tap goes: that overlay's icon, or <paramref name="turnsOff"/> when it turns the overlay off.</summary>
        public static Sprite SwapIcon(HashedString mode, out bool turnsOff)
        {
            turnsOff = false;
            if (!Usable(mode))
            {
                return Icon(Usable(last) ? last : FirstFavourite());
            }
            if (Usable(previous) && previous != mode)
            {
                return Icon(previous);
            }
            turnsOff = true;
            return null;
        }

        /// <summary>The overlay was brought by the tool in hand (Priorities, Germs, Harvest): the Tools button carries it.</summary>
        public static bool ToolBrought(InterfaceTool tool, HashedString mode)
        {
            return tool != null && tool.viewMode == mode;
        }

        private static bool Known(HashedString mode)
        {
            Load();
            return overlays.ContainsKey(mode);
        }

        public static string Name(HashedString mode)
        {
            Load();
            return overlays.TryGetValue(mode, out KeyValuePair<string, Sprite> o) ? o.Key : DeckHud.ToolInHand != null ? ToolName(DeckHud.ToolInHand) : string.Empty;
        }

        public static Sprite Icon(HashedString mode)
        {
            Load();
            return overlays.TryGetValue(mode, out KeyValuePair<string, Sprite> o) ? o.Value : null;
        }

        /// <summary>The overlays the game's menu offers (modded ones too), by mode.</summary>
        private static void Load()
        {
            if (overlays.Count > 0 || OverlayMenu.Instance == null || OverlayMenu.Instance.overlayToggleInfos == null)
            {
                return;
            }
            foreach (KIconToggleMenu.ToggleInfo info in OverlayMenu.Instance.overlayToggleInfos)
            {
                if (info is OverlayMenu.OverlayToggleGroup group)
                {
                    foreach (OverlayMenu.OverlayToggleInfo member in group.toggleInfoGroup)
                    {
                        Add(member);
                    }
                }
                else if (info is OverlayMenu.OverlayToggleInfo overlay)
                {
                    Add(overlay);
                }
            }
        }

        private static void Add(OverlayMenu.OverlayToggleInfo overlay)
        {
            if (!overlays.ContainsKey(overlay.simView))
            {
                overlays[overlay.simView] = new KeyValuePair<string, Sprite>(StripOverlay(overlay.text), Assets.GetSprite(overlay.icon));
            }
        }

        /// <summary>"Power Overlay" → "Power": the button's label is short (the word is the translation's own, <see cref="DeckText.OVERLAY_WORD"/>).</summary>
        private static string StripOverlay(string text)
        {
            string plain = UiText.Plain(text ?? string.Empty);
            string suffix = " " + (string)DeckText.OVERLAY_WORD;
            return plain.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase) ? plain.Substring(0, plain.Length - suffix.Length) : plain;
        }

        private static ToolMenu.ToolInfo Info(InterfaceTool tool)
        {
            ToolMenu menu = ToolMenu.Instance;
            if (menu == null)
            {
                return null;
            }
            if (tools.Count == 0)
            {
                foreach (List<ToolMenu.ToolCollection> row in new[] { menu.basicTools, menu.sandboxTools })
                {
                    if (row == null)
                    {
                        continue;
                    }
                    foreach (ToolMenu.ToolCollection collection in row)
                    {
                        foreach (ToolMenu.ToolInfo info in collection.tools)
                        {
                            if (!string.IsNullOrEmpty(info.toolName) && !tools.ContainsKey(info.toolName))
                            {
                                tools[info.toolName] = info;
                            }
                        }
                    }
                }
            }
            return tool != null && tools.TryGetValue(tool.name, out ToolMenu.ToolInfo found) ? found : null;
        }

        public static string ToolName(InterfaceTool tool)
        {
            ToolMenu.ToolInfo info = Info(tool);
            return info != null ? UiText.Plain(info.text) : tool.name;
        }

        public static Sprite ToolIcon(InterfaceTool tool)
        {
            ToolMenu.ToolInfo info = Info(tool);
            return info != null ? Assets.GetSprite(info.icon) : null;
        }

        /// <summary>The tools wheel's centre: the tool last picked from it (Dig until another is).</summary>
        public static ToolMenu.ToolInfo LastTool => lastTool ?? ToolByName("DigTool");

        public static void SetLastTool(ToolMenu.ToolInfo tool)
        {
            lastTool = tool;
        }

        /// <summary>The X button's corner: the tools wheel's centre when it is not Dig, or null.</summary>
        public static Sprite LastToolIcon => lastTool != null && lastTool.toolName != "DigTool" ? Assets.GetSprite(lastTool.icon) : null;

        public static ToolMenu.ToolInfo ToolByName(string toolName)
        {
            Info(null);
            return toolName != null && tools.TryGetValue(toolName, out ToolMenu.ToolInfo found) ? found : null;
        }

        /// <summary>The game's basic tools in its order (one per tool collection).</summary>
        public static List<ToolMenu.ToolInfo> BasicTools()
        {
            List<ToolMenu.ToolInfo> list = new List<ToolMenu.ToolInfo>();
            if (ToolMenu.Instance == null)
            {
                return list;
            }
            foreach (ToolMenu.ToolCollection collection in ToolMenu.Instance.basicTools)
            {
                foreach (ToolMenu.ToolInfo info in collection.tools)
                {
                    if (!string.IsNullOrEmpty(info.toolName))
                    {
                        list.Add(info);
                    }
                }
            }
            return list;
        }

        /// <summary>Leaving the colony: the menus are rebuilt with the next one.</summary>
        public static void Forget()
        {
            overlays.Clear();
            tools.Clear();
            current = previous = last = HashedString.Invalid;
            lastTool = null;
        }
    }
}
