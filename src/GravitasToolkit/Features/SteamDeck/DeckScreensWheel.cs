using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// D-pad hold: the management screens at fixed places (Skills up, Research right, Starmap down, Priorities left, as the
    /// D-pad taps give them, the others between), Options for the pause menu, a dot on a screen with news. Choosing one
    /// presses its hotkey, so locks and toggling stay the game's. A screen added by another mod takes the widest gap.
    /// Released in the centre, it closes.
    /// </summary>
    internal sealed class ScreensWheel : WheelMode
    {
        private const float Radius = 166f;

        private static readonly Dictionary<global::Action, float> Angles = new Dictionary<global::Action, float>
        {
            { global::Action.ManageSkills, 0f },
            { global::Action.ManageDatabase, 45f },
            { global::Action.ManageResearch, 90f },
            { global::Action.ManageReport, 130f },
            { global::Action.Escape, 160f },
            { global::Action.ManageStarmap, 180f },
            { global::Action.ManageVitals, 225f },
            { global::Action.ManagePriorities, 270f },
            { global::Action.ManageSchedule, 300f },
            { global::Action.ManageConsumables, 330f },
        };

        public ScreensWheel(global::Action opener, bool tapped)
            : base(opener, "Screens", tapped)
        {
            GoTo(0, -1);
        }

        protected override bool HasCentre => false;

        protected override void Fill(int level, int hot)
        {
            ManagementMenu menu = ManagementMenu.Instance;
            List<WheelItem> items = new List<WheelItem>();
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
                    Icon = Assets.GetSprite(info.icon),
                    Name = UiText.Plain(info.text),
                    Locked = !info.toggle.IsInteractable(),
                    News = News(menu, hotkey),
                    Key = DPad(hotkey) ? hotkey : global::Action.NumActions,
                    Choose = () => DeckInput.Tap(hotkey),
                };
                if (Angles.TryGetValue(hotkey, out float angle))
                {
                    item.Angle = angle;
                    items.Add(item);
                }
                else
                {
                    extra.Add(item);
                }
            }
            items.Add(new WheelItem
            {
                Icon = Assets.GetSprite("icon_gear") ?? Assets.GetSprite("iconSettings"),
                Name = DeckText.SCREEN_OPTIONS,
                Angle = Angles[global::Action.Escape],
                Choose = () => DeckInput.Tap(global::Action.Escape),
            });
            items.Sort((a, b) => a.Angle.CompareTo(b.Angle));
            foreach (WheelItem item in extra)
            {
                item.Angle = WidestGap(items);
                items.Add(item);
                items.Sort((a, b) => a.Angle.CompareTo(b.Angle));
            }
            Show(items, Radius, hot);
        }

        private static bool DPad(global::Action action)
        {
            return action == global::Action.ManageSkills || action == global::Action.ManageResearch
                || action == global::Action.ManageStarmap || action == global::Action.ManagePriorities;
        }

        private static bool News(ManagementMenu menu, global::Action hotkey)
        {
            List<ManagementMenuNotification> news = menu.notificationDisplayer != null ? menu.notificationDisplayer.GetNotificationsForAction(hotkey) : null;
            return news != null && news.Count > 0;
        }

        /// <summary>The middle of the widest gap between the angles taken.</summary>
        private static float WidestGap(List<WheelItem> items)
        {
            float best = 0f;
            float at = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                float a = items[i].Angle;
                float b = i + 1 < items.Count ? items[i + 1].Angle : items[0].Angle + 360f;
                if (b - a > best)
                {
                    best = b - a;
                    at = Mathf.Repeat(a + (b - a) / 2f, 360f);
                }
            }
            return at;
        }

        protected override WheelHub Hub(WheelItem aimed)
        {
            if (aimed == null)
            {
                return new WheelHub { Big = DeckText.SCREENS };
            }
            return new WheelHub { Crumb = DeckText.SCREENS, Big = aimed.Name, Sub = aimed.Locked ? (string)DeckText.NEEDS_RESEARCH : null };
        }
    }
}
