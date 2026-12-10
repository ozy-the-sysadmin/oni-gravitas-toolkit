using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// D-pad hold: the management screens evenly round the ring, in an order that keeps the four the D-pad taps open
    /// near their arrows (Skills up, Research right, Starmap down, Priorities left) and the Duplicant screens together,
    /// with Options (the pause menu) and Red Alert for the asteroid in view (the game's own Red Alert button is in the row
    /// the compact interface hides) among them; an amber dot on a screen with news. Choosing a screen presses its hotkey,
    /// so locks and toggling stay the game's. A screen added by another mod comes last. Released in the centre, it closes.
    /// </summary>
    internal sealed class ScreensWheel : WheelMode
    {
        private const float Radius = 170f;

        /// <summary>Clockwise from the top, evenly spaced: with all eleven, Research falls at 98°, Starmap at 196°, Priorities at 262°.</summary>
        private static readonly global::Action[] Order =
        {
            global::Action.ManageSkills, global::Action.ManageVitals, global::Action.ManageDatabase,
            global::Action.ManageResearch, global::Action.ManageReport, RedAlertSlot,
            global::Action.ManageStarmap, global::Action.Escape,
            global::Action.ManagePriorities, global::Action.ManageSchedule, global::Action.ManageConsumables,
        };

        /// <summary>Red Alert's place in <see cref="Order"/> (no hotkey of its own).</summary>
        private const global::Action RedAlertSlot = global::Action.NumActions;

        public ScreensWheel(global::Action opener, bool tapped)
            : base(opener, "Screens", tapped)
        {
            GoTo(0, -1);
        }

        protected override bool HasCentre => false;

        protected override void Fill(int level, int hot)
        {
            ManagementMenu menu = ManagementMenu.Instance;
            Dictionary<global::Action, WheelItem> known = new Dictionary<global::Action, WheelItem>();
            List<WheelItem> extra = new List<WheelItem>();
            foreach (KIconToggleMenu.ToggleInfo info in menu.toggleInfo)
            {
                if (info.hotKey == global::Action.NumActions || info.toggle == null || !info.toggle.gameObject.activeInHierarchy)
                {
                    continue;
                }
                global::Action hotkey = info.hotKey;
                WheelItem item = new WheelItem
                {
                    Id = hotkey,
                    Icon = Assets.GetSprite(info.icon),
                    Name = Titled(UiText.Plain(info.text)),
                    Locked = !info.toggle.IsInteractable(),
                    News = News(menu, hotkey),
                    Choose = () => DeckInput.Tap(hotkey),
                };
                if (System.Array.IndexOf(Order, hotkey) >= 0)
                {
                    known[hotkey] = item;
                }
                else
                {
                    extra.Add(item);
                }
            }
            known[global::Action.Escape] = new WheelItem
            {
                Icon = Assets.GetSprite("icon_gear") ?? Assets.GetSprite("iconSettings"),
                Name = DeckText.SCREEN_OPTIONS,
                Choose = () => DeckInput.Tap(global::Action.Escape),
            };
            if (Hud.DeckHud.Shown)
            {
                WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;
                if (world != null && world.AlertManager != null)
                {
                    AlertStateManager.Instance alerts = world.AlertManager;
                    bool on = alerts.IsRedAlertToggledOn();
                    MeterScreen meters = Object.FindAnyObjectByType<MeterScreen>();
                    known[RedAlertSlot] = new WheelItem
                    {
                        Id = RedAlertSlot,
                        Icon = RedAlertIcon(meters),
                        Name = DeckText.RED_ALERT,
                        Sub = on ? (string)DeckText.ON : (string)DeckText.OFF,
                        Choose = () => alerts.ToggleRedAlert(!alerts.IsRedAlertToggledOn()),
                    };
                }
            }
            List<WheelItem> items = new List<WheelItem>();
            foreach (global::Action action in Order)
            {
                if (known.TryGetValue(action, out WheelItem item))
                {
                    items.Add(item);
                }
            }
            items.AddRange(extra);
            Show(items, Radius, hot);
        }

        /// <summary>The menu's names are in capitals (VITALS): shown as the game writes them elsewhere (Vitals), like Options.</summary>
        private static string Titled(string name)
        {
            bool upper = false;
            foreach (char c in name)
            {
                if (char.IsLower(c))
                {
                    return name;
                }
                upper |= char.IsUpper(c);
            }
            if (!upper)
            {
                return name;
            }
            System.Globalization.TextInfo text = System.Globalization.CultureInfo.CurrentCulture.TextInfo;
            return text.ToTitleCase(text.ToLower(name));
        }

        /// <summary>The icon on the game's Red Alert button (its "FG" image), or null.</summary>
        private static Sprite RedAlertIcon(MeterScreen meters)
        {
            Transform icon = meters != null && meters.RedAlertButton != null ? meters.RedAlertButton.transform.Find("FG") : null;
            return icon != null && icon.TryGetComponent(out UnityEngine.UI.Image image) ? image.sprite : null;
        }

        private static bool News(ManagementMenu menu, global::Action hotkey)
        {
            List<ManagementMenuNotification> news = menu.notificationDisplayer != null ? menu.notificationDisplayer.GetNotificationsForAction(hotkey) : null;
            return news != null && news.Count > 0;
        }

        protected override WheelHub Hub(WheelItem aimed)
        {
            if (aimed == null)
            {
                return new WheelHub { Big = DeckText.SCREENS };
            }
            return new WheelHub { Crumb = DeckText.SCREENS, Big = aimed.Name, Sub = aimed.Locked ? (string)DeckText.NEEDS_RESEARCH : aimed.Sub };
        }
    }
}
