using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GravitasToolkit.Core;
using GravitasToolkit.Features.SteamDeck.Hud;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// R4 hold: the player's favourite overlays (up to six) and All. The centre brings back the last overlay, or turns off
    /// the one on. In All every overlay the game's menu offers, a star on the favourites; Y marks one. L1 / R1 on
    /// Temperature step its legend's modes (Absolute, Relative, ...), through the game's own legend filters.
    /// </summary>
    internal sealed class OverlayWheel : WheelMode
    {
        private const float FirstRadius = 166f;
        private const float AllRadius = 200f;

        private static FieldInfo modeInfosField;
        private static FieldInfo modeField;

        private readonly DeckFavouriteList<HashedString> favourites;
        private string favouriteNote;

        public OverlayWheel(global::Action opener, bool tapped)
            : base(opener, "Overlays", tapped)
        {
            favourites = new DeckFavouriteList<HashedString>(DeckFavourites.Overlays());
            GoTo(0, -1);
        }

        private static HashedString On => OverlayScreen.Instance != null ? OverlayScreen.Instance.mode : OverlayModes.None.ID;

        /// <summary>Every overlay the menu offers, in its order; a group gives the member it shows now.</summary>
        private static List<OverlayMenu.OverlayToggleInfo> Offered()
        {
            List<OverlayMenu.OverlayToggleInfo> list = new List<OverlayMenu.OverlayToggleInfo>();
            foreach (KIconToggleMenu.ToggleInfo info in OverlayMenu.Instance.overlayToggleInfos)
            {
                OverlayMenu.OverlayToggleInfo overlay = info is OverlayMenu.OverlayToggleGroup group ? group.GetActiveToggleInfo() : info as OverlayMenu.OverlayToggleInfo;
                if (overlay != null)
                {
                    list.Add(overlay);
                }
            }
            return list;
        }

        /// <summary>An overlay by mode, group members included.</summary>
        private static OverlayMenu.OverlayToggleInfo Find(HashedString mode)
        {
            foreach (KIconToggleMenu.ToggleInfo info in OverlayMenu.Instance.overlayToggleInfos)
            {
                if (info is OverlayMenu.OverlayToggleGroup group)
                {
                    foreach (OverlayMenu.OverlayToggleInfo member in group.toggleInfoGroup)
                    {
                        if (member.simView == mode)
                        {
                            return member;
                        }
                    }
                }
                else if (info is OverlayMenu.OverlayToggleInfo overlay && overlay.simView == mode)
                {
                    return overlay;
                }
            }
            return null;
        }

        protected override void Fill(int level, int hot)
        {
            List<WheelItem> items = new List<WheelItem>();
            if (level == 0)
            {
                foreach (HashedString mode in favourites.Ids)
                {
                    OverlayMenu.OverlayToggleInfo overlay = Find(mode);
                    if (overlay != null)
                    {
                        items.Add(Item(overlay));
                    }
                }
                items.Add(new WheelItem { IsAll = true, Name = DeckText.ALL });
                Show(items, FirstRadius, hot == -2 ? items.Count - 1 : hot);
                return;
            }
            HashedString last = DeckOverlays.Last;
            int lastIndex = -1;
            foreach (OverlayMenu.OverlayToggleInfo overlay in Offered())
            {
                if (overlay.simView == last)
                {
                    lastIndex = items.Count;
                }
                items.Add(Item(overlay));
            }
            Show(items, AllRadius, lastIndex);
        }

        private WheelItem Item(OverlayMenu.OverlayToggleInfo overlay)
        {
            HashedString mode = overlay.simView;
            return new WheelItem
            {
                Icon = Assets.GetSprite(overlay.icon),
                Name = DeckOverlays.Name(mode),
                Locked = !overlay.IsUnlocked(),
                Favourite = Level > 0 && favourites.Contains(mode),
                Id = mode,
                Choose = () => Pick(mode),
            };
        }

        private void Pick(HashedString mode)
        {
            HashedString on = On;
            if (ChosenByRelease && DeckOverlays.Usable(on) && mode == DeckOverlays.TapTarget(on))
            {
                DeckNudges.Show(DeckNudges.TapR4, DeckText.NUDGE_TAP_R4);
            }
            OverlayScreen.Instance.ToggleOverlay(on == mode ? OverlayModes.None.ID : mode);
        }

        protected override void Centre()
        {
            HashedString on = On;
            OverlayScreen.Instance.ToggleOverlay(DeckOverlays.Usable(on) ? OverlayModes.None.ID : DeckOverlays.Last);
        }

        private static string CentreText(out Sprite icon)
        {
            HashedString on = On;
            if (DeckOverlays.Usable(on))
            {
                icon = DeckOverlays.Icon(on);
                return string.Format(DeckText.OVERLAY_OFF, DeckOverlays.Name(on));
            }
            HashedString last = DeckOverlays.Last;
            icon = DeckOverlays.Icon(last);
            return DeckOverlays.Name(last);
        }

        protected override WheelHub Hub(WheelItem aimed)
        {
            string centre = CentreText(out Sprite icon);
            WheelHub hub = new WheelHub { Crumb = Level > 0 ? (string)DeckText.ALL_OVERLAYS : (string)DeckText.HOLD_OVERLAYS };
            if (aimed == null)
            {
                hub.Icon = icon;
                hub.Big = centre;
                hub.Sub = DeckText.CENTRE;
                return hub;
            }
            hub.Tap = string.Format(DeckText.CENTRE_DOES, centre);
            if (aimed.IsAll)
            {
                hub.Big = DeckText.ALL;
                return hub;
            }
            HashedString mode = (HashedString)aimed.Id;
            hub.Big = aimed.Name;
            if (aimed.Locked)
            {
                hub.Sub = DeckText.NEEDS_RESEARCH;
            }
            else if (mode == OverlayModes.Temperature.ID && TemperatureFilters() != null)
            {
                hub.Sub = FilterName(TemperatureFilters(), FilterIndex(TemperatureFilters()));
                hub.SubKeys = new[] { global::Action.ZoomOut, global::Action.ZoomIn };
            }
            else if (favouriteNote != null || Level > 0)
            {
                hub.Sub = FavouriteLine(mode);
                hub.SubKeys = new[] { global::Action.BuildingCancel };
            }
            else if (On == mode)
            {
                hub.Sub = DeckText.OVERLAY_IS_ON;
            }
            return hub;
        }

        private string FavouriteLine(HashedString mode)
        {
            return string.Format(favourites.Contains(mode) ? DeckText.FAVOURITE_COUNT : DeckText.FAVOURITES_COUNT, favourites.Count, DeckFavourites.Max);
        }

        protected override void ToggleFavourite(WheelItem item)
        {
            HashedString mode = (HashedString)item.Id;
            if (!favourites.Toggle(mode, Level == 0))
            {
                int index = View.Hot;
                View.Shake(index);
                DeckWheels.PlaySound("Negative");
                favouriteNote = string.Empty;
                RefreshHub();
                View.WarnSub();
                return;
            }
            if (Level == 0)
            {
                item.Dimmed = !favourites.Contains(mode);
            }
            else
            {
                item.Favourite = favourites.Contains(mode);
            }
            favouriteNote = string.Empty;
            DeckWheels.PlaySound("HUD_Click");
            RefreshHub();
        }

        protected override void Alt(bool up)
        {
            WheelItem aimed = View.HotItem;
            if (aimed == null || aimed.IsAll || (HashedString)aimed.Id != OverlayModes.Temperature.ID)
            {
                return;
            }
            StepTemperature(up);
        }

        protected override void Closed()
        {
            if (favourites.Changed)
            {
                DeckFavourites.SetOverlays(favourites.Ids);
                DeckFavourites.Save();
            }
        }

        // ---- Temperature's legend modes ----

        /// <summary>The Temperature overlay's legend filters (the game's own, kept on its mode), or null.</summary>
        private static ToolParameterMenu.ToggleData[] TemperatureFilters()
        {
            OverlayModes.Mode mode = LiveMode(OverlayModes.Temperature.ID);
            return mode?.legendFilters;
        }

        private static OverlayModes.Mode LiveMode(HashedString id)
        {
            try
            {
                if (modeInfosField == null)
                {
                    modeInfosField = AccessTools.Field(typeof(OverlayScreen), "modeInfos");
                }
                if (!(modeInfosField?.GetValue(OverlayScreen.Instance) is IDictionary infos) || !infos.Contains(id))
                {
                    return null;
                }
                object info = infos[id];
                if (modeField == null)
                {
                    modeField = AccessTools.Field(info.GetType(), "mode");
                }
                return modeField?.GetValue(info) as OverlayModes.Mode;
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.OverlayMode", e);
                return null;
            }
        }

        private static int FilterIndex(ToolParameterMenu.ToggleData[] filters)
        {
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].IsOn)
                {
                    return i;
                }
            }
            return 0;
        }

        private static string FilterName(ToolParameterMenu.ToggleData[] filters, int index)
        {
            return Strings.Get("STRINGS.UI.TOOLS.FILTERLAYERS." + filters[index].name + ".NAME");
        }

        /// <summary>
        /// The next legend mode, clamped (a firm pulse at an end). With Temperature on, the legend's own toggle is clicked
        /// (the legend follows); off, the mode's filters are set as the legend sets them, for when it comes on.
        /// </summary>
        private static void StepTemperature(bool up)
        {
            OverlayModes.Mode mode = LiveMode(OverlayModes.Temperature.ID);
            ToolParameterMenu.ToggleData[] filters = mode?.legendFilters;
            if (filters == null || filters.Length == 0)
            {
                return;
            }
            int current = FilterIndex(filters);
            int next = current + (up ? 1 : -1);
            while (next >= 0 && next < filters.Length && filters[next].state == ToolParameterMenu.ToggleState.Disabled)
            {
                next += up ? 1 : -1;
            }
            if (next < 0 || next >= filters.Length)
            {
                AtEnd();
                return;
            }
            DeckWheels.PlaySound("HUD_Click");
            if (On == OverlayModes.Temperature.ID && OverlayLegend.Instance != null && OverlayLegend.Instance.TryClickFilter(filters[next].name))
            {
                return;
            }
            foreach (ToolParameterMenu.ToggleData filter in filters)
            {
                if (filter.state != ToolParameterMenu.ToggleState.Disabled)
                {
                    filter.state = ToolParameterMenu.ToggleState.Off;
                }
            }
            filters[next].state = ToolParameterMenu.ToggleState.On;
            mode.OnFiltersChanged();
        }
    }
}
