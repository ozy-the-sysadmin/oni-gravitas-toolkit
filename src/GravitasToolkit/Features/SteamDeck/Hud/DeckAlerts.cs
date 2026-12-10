using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The alerts list (touch "+n more" under the column's alerts, or Alerts in the Screens wheel): while Red Alert is on for the asteroid in
    /// view, a row for it first (A turns it off; the game's Red Alert button turns it on), then the game's notifications, red ones first, then the newest, with the asteroids they are
    /// on. A or a touch on a row goes to the alert's cause (again: the next one, as the game's own list does), Y dismisses
    /// a message, B closes. The cursor stays free: A with the cursor moved off the list is a click in the world, as with
    /// the game's own list, and closes this one.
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
            DeckColumn.MarkSeen();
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
            Refresh(true);
        }

        /// <summary>The hidden kinds are listed instead of the alerts (Hide alerts on).</summary>
        private bool showingHidden;
        /// <summary>Y is down on the list: its release dismisses, a hold hides the kind (Hide alerts on).</summary>
        private float yDownAt = -1f;
        private bool yHeldFired;

        private void Header()
        {
            bool hide = Features.HideAlerts.On;
            panel.SetHeader(null, showingHidden ? (string)DeckText.HIDDEN_ALERTS_HEAD : (string)DeckText.ALERTS,
                hide ? (showingHidden ? (string)DeckText.HIDDEN_HINT : (string)DeckText.ALERTS_HINT) : null, hide ? 52f : 36f);
        }

        /// <summary>A touch acts at once, as a click on the game's own list does.</summary>
        private void OnTap(int index, int cell)
        {
            panel.FocusOn(index);
            panel.ActA();
        }

        internal static bool IsRed(NotificationType type) => type == NotificationType.Bad || type == NotificationType.DuplicantThreatening;

        private static int Rank(Notification n)
        {
            return IsRed(n.Type) ? 0 : n.Type == NotificationType.BadMinor ? 1 : 2;
        }

        /// <summary>The game's notification entries, red ones first, then the yellow ones, then the rest, newest first in each.</summary>
        internal static void Sorted(NotificationScreen screen, List<NotificationScreen.Entry> into)
        {
            into.Clear();
            if (screen == null)
            {
                return;
            }
            foreach (NotificationScreen.Entry e in screen.entries)
            {
                if (e.notifications.Count > 0)
                {
                    into.Add(e);
                }
            }
            into.Sort((a, b) =>
            {
                int r = Rank(a.notifications[0]).CompareTo(Rank(b.notifications[0]));
                return r != 0 ? r : b.notifications[0].Time.CompareTo(a.notifications[0].Time);
            });
        }

        private void Refresh(bool first)
        {
            if (showingHidden && !Features.HideAlerts.On)
            {
                showingHidden = false;
                first = true;
            }
            if (showingHidden)
            {
                RefreshHidden(first);
                return;
            }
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
            int hiddenCount = Features.HideAlerts.On ? Features.HideAlerts.Hidden.Count : -1;
            signature = signature * 13 + hiddenCount;
            if (!first && signature == shownSignature)
            {
                return;
            }
            shownSignature = signature;
            List<PanelRow> rows = new List<PanelRow>();
            if (world != null && redAlert)
            {
                WorldContainer target = world;
                rows.Add(new PanelRow
                {
                    Name = DeckText.RED_ALERT,
                    Sub = world.GetProperName(),
                    Right = DeckText.ON,
                    RightColour = Color.white,
                    Fill = new Color(190f / 255f, 52f / 255f, 44f / 255f, 0.9f),
                    OnA = () =>
                    {
                        if (target.AlertManager != null)
                        {
                            target.AlertManager.ToggleRedAlert(false);
                        }
                        Refresh(true);
                    },
                });
            }
            int firstEntry = rows.Count;
            int firstUnreadRed = -1;
            Sorted(screen, shownEntries);
            foreach (NotificationScreen.Entry e in shownEntries)
            {
                rows.Add(EntryRow(screen, e));
                if (firstUnreadRed < 0 && IsRed(e.notifications[0].Type))
                {
                    firstUnreadRed = rows.Count - 1;
                }
            }
            if (hiddenCount > 0)
            {
                rows.Add(new PanelRow
                {
                    Icon = Features.HideAlerts.EyeSlash,
                    IconTint = DeckLook.Grey,
                    Name = DeckText.HIDDEN_ALERTS,
                    NameColour = DeckLook.Grey,
                    Value = hiddenCount.ToString(),
                    ValueColour = DeckLook.Grey,
                    Chevron = true,
                    OnA = () =>
                    {
                        showingHidden = true;
                        Refresh(true);
                    },
                });
            }
            int focus = first ? (firstUnreadRed >= 0 ? firstUnreadRed : Mathf.Min(firstEntry, rows.Count - 1)) : panel.Focus;
            if (first)
            {
                Header();
            }
            panel.SetRows(rows, focus);
        }

        private void RefreshHidden(bool first)
        {
            IReadOnlyList<string> titles = Features.HideAlerts.Hidden;
            int signature = -1000 - titles.Count;
            if (!first && signature == shownSignature)
            {
                return;
            }
            shownSignature = signature;
            if (titles.Count == 0)
            {
                showingHidden = false;
                Refresh(true);
                return;
            }
            List<PanelRow> rows = new List<PanelRow>();
            foreach (string title in titles)
            {
                string kind = title;
                rows.Add(new PanelRow
                {
                    Name = UiText.Plain(kind),
                    OnA = () =>
                    {
                        Features.HideAlerts.Show(kind);
                        Refresh(true);
                    },
                });
            }
            Header();
            panel.SetRows(rows, first ? 0 : panel.Focus);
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
            bool hide = Features.HideAlerts.On;
            string title = n.titleText;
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
                FocusGlyph = message || hide ? global::Action.BuildingCancel : global::Action.NumActions,
                FocusIcon = hide ? Features.HideAlerts.EyeSlash : null,
                OnFocusIcon = hide ? () =>
                {
                    Features.HideAlerts.Hide(title);
                    Refresh(true);
                } : (System.Action)null,
                OnA = () =>
                {
                    DeckInput.Open(null);
                    NotificationScreen.Instance?.OnClick(chosen);
                },
                OnY = hide ? () =>
                {
                    Features.HideAlerts.Dismiss(title);
                    Refresh(false);
                } : message ? () =>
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
                        if (!panel.ClaimA())
                        {
                            return false;
                        }
                        panel.ActA();
                    }
                    return true;
                case global::Action.BuildingCancel:
                    if (!Features.HideAlerts.On || showingHidden)
                    {
                        if (down && !showingHidden)
                        {
                            panel.ActY();
                        }
                        return true;
                    }
                    // Hide alerts: the release dismisses, a hold (Tick) hides the kind.
                    if (down)
                    {
                        yDownAt = Time.unscaledTime;
                        yHeldFired = false;
                    }
                    else if (yDownAt >= 0f)
                    {
                        yDownAt = -1f;
                        if (!yHeldFired)
                        {
                            panel.ActY();
                        }
                    }
                    return true;
                case global::Action.MouseRight:
                    if (down)
                    {
                        if (showingHidden)
                        {
                            showingHidden = false;
                            Refresh(true);
                        }
                        else
                        {
                            DeckInput.Open(null);
                        }
                    }
                    return true;
                case global::Action.ZoomIn:
                case global::Action.ZoomOut:
                    return true;
                default:
                    return false;
            }
        }

        public bool HoldsCursor => false;

        public void Tick(Vector2 stick)
        {
            if (yDownAt >= 0f && !yHeldFired && Time.unscaledTime - yDownAt >= DeckInput.HoldSeconds)
            {
                yHeldFired = true;
                PanelRow row = panel.Focused;
                if (row != null && row.OnFocusIcon != null)
                {
                    DeckHaptics.Firm();
                    DeckWheels.PlaySound("HUD_Click");
                    row.OnFocusIcon();
                }
            }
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
