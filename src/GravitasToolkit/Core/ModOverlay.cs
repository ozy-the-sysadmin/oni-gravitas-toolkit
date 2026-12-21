using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// An overlay the mod adds to the overlay menu. It takes five registrations, which the game redoes on every colony load:
    /// the mode (OverlayScreen.RegisterModes), its per-cell colour function (SimDebugView.getColourFuncs, called from worker
    /// threads), its menu button (OverlayMenu.InitializeToggles), its legend (OverlayLegend.OnSpawn) and an entry in
    /// StatusItem's overlay table (without it the game logs a warning each time a hover card asks about the overlay). The
    /// feature's patches on those methods call the <c>At</c> methods; <see cref="SetLive"/> adds the overlay to the colony
    /// on screen when the option is turned on in game, and takes its button away when it is turned off.
    /// </summary>
    internal sealed class ModOverlay
    {
        private readonly HashedString id;
        private readonly Func<OverlayModes.Mode> newMode;
        private readonly Func<SimDebugView, int, Color> colour;
        private readonly string icon;
        private readonly Func<string> buttonText;
        private readonly Func<string> buttonTooltip;
        private readonly Func<string> legendTitle;

        public ModOverlay(HashedString id, Func<OverlayModes.Mode> newMode, Func<SimDebugView, int, Color> colour, string icon,
            Func<string> buttonText, Func<string> buttonTooltip, Func<string> legendTitle)
        {
            this.id = id;
            this.newMode = newMode;
            this.colour = colour;
            this.icon = icon;
            this.buttonText = buttonText;
            this.buttonTooltip = buttonTooltip;
            this.legendTitle = legendTitle;
        }

        public void AtRegisterModes(OverlayScreen screen)
        {
            screen.RegisterMode(newMode());
        }

        public void AtSimDebugView(SimDebugView view, bool on)
        {
            if (!on)
            {
                // The table is static: drop an entry left by an earlier colony loaded with the option on.
                StatusItem.overlayBitfieldMap.Remove(id);
                return;
            }
            view.getColourFuncs[id] = colour;
            StatusItem.overlayBitfieldMap[id] = StatusItem.StatusItemOverlays.None;
        }

        public void AtMenu(OverlayMenu menu)
        {
            if (menu.overlayToggleInfos != null && ButtonIndex(menu) < 0)
            {
                string text = buttonText();
                menu.overlayToggleInfos.Add(new OverlayMenu.OverlayToggleInfo(text, icon, id, "", global::Action.NumActions, buttonTooltip(), text));
            }
        }

        public void AtLegend(OverlayLegend legend)
        {
            List<OverlayLegend.OverlayInfo> infos = legend.overlayInfoList;
            if (legend != OverlayLegend.Instance || infos == null || infos.Exists(info => info.mode == id))
            {
                return;
            }
            infos.Add(new OverlayLegend.OverlayInfo
            {
                name = legendTitle(),
                mode = id,
                infoUnits = new List<OverlayLegend.OverlayInfoUnit>(),
                isProgrammaticallyPopulated = true,
            });
        }

        /// <summary>
        /// Turned on in a colony: each registration it lacks, and the menu's buttons rebuilt. Turned off: the overlay closed
        /// if open and its button gone; the mode, colours and legend stay registered, unreachable, until the next load.
        /// </summary>
        public void SetLive(bool on)
        {
            OverlayScreen screen = OverlayScreen.Instance;
            OverlayMenu menu = OverlayMenu.Instance;
            if (screen == null || menu == null || menu.overlayToggleInfos == null)
            {
                return;
            }
            if (on)
            {
                if (!screen.modeInfos.ContainsKey(id))
                {
                    AtRegisterModes(screen);
                }
                if (SimDebugView.Instance != null)
                {
                    AtSimDebugView(SimDebugView.Instance, true);
                }
                if (OverlayLegend.Instance != null)
                {
                    AtLegend(OverlayLegend.Instance);
                }
                if (ButtonIndex(menu) < 0)
                {
                    AtMenu(menu);
                    menu.Refresh();
                }
                return;
            }
            if (screen.mode == id)
            {
                screen.ToggleOverlay(OverlayModes.None.ID);
            }
            int at = ButtonIndex(menu);
            if (at >= 0)
            {
                menu.overlayToggleInfos.RemoveAt(at);
                menu.Refresh();
            }
        }

        private int ButtonIndex(OverlayMenu menu) =>
            menu.overlayToggleInfos.FindIndex(info => info is OverlayMenu.OverlayToggleInfo overlay && overlay.simView == id);
    }
}
