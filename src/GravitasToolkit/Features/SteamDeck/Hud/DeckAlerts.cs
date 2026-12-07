using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The alerts list (hold View, or touch the alerts plate): Red Alert for the asteroid in view first (A turns it on or
    /// off), then the game's notifications, red ones first, then the newest, with the asteroids they are on. A goes to
    /// the alert's cause (again: the next one, as the game's own list does), Y dismisses a message, B or hold View closes.
    /// </summary>
    internal sealed class DeckAlerts : IDeckMode
    {
        private static DeckAlerts open;

        private readonly DeckListPanel panel;
        private readonly List<NotificationScreen.Entry> shownEntries = new List<NotificationScreen.Entry>();
        private float nextRefresh;
        private int shownSignature = -1;

        public static bool IsOpen => open != null && DeckInput.Mode == open;

        public static void Toggle()
        {
            if (IsOpen)
            {
                DeckInput.Open(null);
                return;
            }
            if (!DeckHud.Shown || ModalScreens.AnyShown())
            {
                return;
            }
            DeckTopBar.MarkSeen();
            DeckInput.Open(new DeckAlerts());
        }

        public static void Forget()
        {
            open = null;
        }

        private DeckAlerts()
        {
            open = this;
            panel = new DeckListPanel(DeckHud.Root, "Alerts", 6f, 44f, 396f, 700f, OnTap);
            panel.SetHeader(null, DeckText.ALERTS, null, 36f);
            Refresh(true);
        }

        private void OnTap(int index, int cell)
        {
            panel.TapFocusThenAct(index, cell);
        }

        private static bool IsRed(NotificationType type) => type == NotificationType.Bad || type == NotificationType.DuplicantThreatening;

        private static int Rank(Notification n)
        {
            return IsRed(n.Type) ? 0 : n.Type == NotificationType.BadMinor ? 1 : 2;
        }

        private void Refresh(bool first)
        {
            NotificationScreen screen = NotificationScreen.Instance;
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;
            int signature = screen != null ? screen.entries.Count * 397 : 0;
            if (screen != null)
            {
                foreach (NotificationScreen.Entry e in screen.entries)
                {
                    signature = signature * 31 + e.notifications.Count;
                }
            }
            bool redAlert = world != null && world.AlertManager != null && world.AlertManager.IsRedAlertToggledOn();
            signature = signature * 2 + (redAlert ? 1 : 0) + (world != null ? world.id * 7919 : 0);
            if (!first && signature == shownSignature)
            {
                return;
            }
            shownSignature = signature;
            List<PanelRow> rows = new List<PanelRow>();
            if (world != null)
            {
                WorldContainer target = world;
                rows.Add(new PanelRow
                {
                    Name = DeckText.RED_ALERT,
                    Sub = world.GetProperName(),
                    Right = redAlert ? (string)DeckText.ON : (string)DeckText.OFF,
                    RightColour = redAlert ? Color.white : DeckLook.Grey,
                    Fill = redAlert ? new Color(190f / 255f, 52f / 255f, 44f / 255f, 0.9f) : Color.clear,
                    OnA = () =>
                    {
                        if (target.AlertManager != null)
                        {
                            target.AlertManager.ToggleRedAlert(!target.AlertManager.IsRedAlertToggledOn());
                        }
                        Refresh(true);
                    },
                });
            }
            shownEntries.Clear();
            int firstUnreadRed = -1;
            if (screen != null)
            {
                foreach (NotificationScreen.Entry e in screen.entries)
                {
                    if (e.notifications.Count > 0)
                    {
                        shownEntries.Add(e);
                    }
                }
                shownEntries.Sort((a, b) =>
                {
                    int r = Rank(a.notifications[0]).CompareTo(Rank(b.notifications[0]));
                    return r != 0 ? r : b.notifications[0].Time.CompareTo(a.notifications[0].Time);
                });
                foreach (NotificationScreen.Entry e in shownEntries)
                {
                    rows.Add(EntryRow(screen, e));
                    if (firstUnreadRed < 0 && IsRed(e.notifications[0].Type))
                    {
                        firstUnreadRed = rows.Count - 1;
                    }
                }
            }
            int focus = first ? (firstUnreadRed >= 0 ? firstUnreadRed : rows.Count > 1 ? 1 : 0) : panel.Focus;
            panel.SetRows(rows, focus);
        }

        private PanelRow EntryRow(NotificationScreen screen, NotificationScreen.Entry entry)
        {
            Notification n = entry.notifications[0];
            bool red = IsRed(n.Type);
            Color colour = red ? DeckLook.Red : n.Type == NotificationType.BadMinor ? DeckLook.Amber : DeckLook.Soft;
            // One count per asteroid holding it, most first.
            Dictionary<int, int> perWorld = new Dictionary<int, int>();
            foreach (Notification each in entry.notifications)
            {
                int id = WorldOf(each);
                perWorld[id] = perWorld.TryGetValue(id, out int c) ? c + 1 : 1;
            }
            List<KeyValuePair<int, int>> groups = new List<KeyValuePair<int, int>>(perWorld);
            groups.Sort((a, b) => b.Value.CompareTo(a.Value));
            string sub = string.Empty;
            if (groups.Count > 1 || groups.Count == 1 && groups[0].Key != ClusterManager.Instance.activeWorldId && groups[0].Key >= 0)
            {
                List<string> parts = new List<string>();
                foreach (KeyValuePair<int, int> g in groups)
                {
                    WorldContainer w = g.Key >= 0 ? ClusterManager.Instance.GetWorld(g.Key) : null;
                    parts.Add((w != null ? w.GetProperName() : "?") + " " + g.Value);
                }
                sub = string.Join(" · ", parts);
            }
            NotificationScreen.Entry chosen = entry;
            bool message = n.Type == NotificationType.Messages;
            return new PanelRow
            {
                Icon = screen.GetNotificationIcon(n.Type),
                IconTint = colour,
                Name = UiText.Plain(n.titleText),
                Sub = sub,
                Bold = red,
                Bar = colour,
                Fill = red ? new Color(1f, 106f / 255f, 85f / 255f, 0.10f) : Color.clear,
                Value = entry.notifications.Count > 1 ? entry.notifications.Count.ToString() : string.Empty,
                ValueColour = DeckLook.Grey3,
                FocusGlyph = message ? global::Action.BuildingCancel : global::Action.NumActions,
                OnA = () =>
                {
                    DeckInput.Open(null);
                    NotificationScreen.Instance?.OnClick(chosen);
                },
                OnY = message ? () =>
                {
                    foreach (Notification each in new List<Notification>(chosen.notifications))
                    {
                        each.Clear();
                    }
                    Refresh(false);
                } : (System.Action)null,
            };
        }

        private static int WorldOf(Notification n)
        {
            if (n.clickFocus != null)
            {
                return n.clickFocus.gameObject.GetMyWorldId();
            }
            return n.Notifier != null ? n.Notifier.gameObject.GetMyWorldId() : -1;
        }

        // ---- IDeckMode ----

        public bool OnButton(global::Action action, bool down)
        {
            switch (action)
            {
                case global::Action.ManageSkills:
                case global::Action.ManageStarmap:
                    if (down)
                    {
                        panel.Step(action == global::Action.ManageSkills ? -1 : 1);
                    }
                    return true;
                case global::Action.ManagePriorities:
                case global::Action.ManageResearch:
                    if (down)
                    {
                        panel.StepCell(action == global::Action.ManageResearch ? 1 : -1);
                    }
                    return true;
                case global::Action.MouseLeft:
                    if (down)
                    {
                        panel.ActA();
                    }
                    return true;
                case global::Action.BuildingCancel:
                    if (down)
                    {
                        panel.ActY();
                    }
                    return true;
                case global::Action.MouseRight:
                    if (down)
                    {
                        DeckInput.Open(null);
                    }
                    return true;
                case global::Action.ZoomIn:
                case global::Action.ZoomOut:
                    return true;
                default:
                    return false;
            }
        }

        public void Tick(Vector2 stick)
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 1f;
                Refresh(false);
            }
        }

        public void Close()
        {
            panel.Destroy();
            if (open == this)
            {
                open = null;
            }
        }
    }
}
