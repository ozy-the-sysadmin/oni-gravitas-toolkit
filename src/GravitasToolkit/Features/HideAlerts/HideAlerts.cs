using System;
using System.Collections.Generic;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Any entry of the game's alert list can be dismissed (its alerts leave the list until the game raises one again) or
    /// hidden for good by kind (its title, as the game shows it), until shown again from the hidden list.
    ///
    /// Only the list is changed. NotificationScreen.AddNotification is where the game puts a notification on its list
    /// (and plays its ding): it is skipped for a hidden kind or a dismissed notification, which waits in
    /// <see cref="held"/> so that showing the kind again, or turning the feature off, puts it back. The owner's removal
    /// (the condition ended, the object gone) reaches NotificationScreen.RemoveNotification, which drops it from there,
    /// so the game raising it again later is a new arrival. A schedule block's alert has a chime of its own, played beside
    /// the list: a hidden one is stopped with it (ScheduleManager.PlayScheduleAlarm). The Deck's lists read the game's list, so they follow.
    /// The hidden kinds belong to the player and live in the mod's settings file, like the muted building types.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:iconWarning", IdeaBy = "Cairath", IdeaMod = "No 'Long Commutes'")]
    internal sealed class HideAlerts : Feature
    {
        private static LocString DISMISS_TIP = "Dismiss: it comes back when the game raises it again";
        private static LocString HIDE_TIP = "Hide \"{0}\" always (the hidden list brings it back)";
        private static LocString HIDDEN_COUNT = "{0} hidden";
        private static LocString HIDDEN_TITLE = "Hidden alerts";
        private static LocString SHOW = "Show";

        internal static string DismissTip => DISMISS_TIP;
        internal static string HideTip(string title) => string.Format(HIDE_TIP, title);
        internal static string HiddenCount(int count) => string.Format(HIDDEN_COUNT, count);
        internal static string HiddenTitle => HIDDEN_TITLE;
        internal static string ShowText => SHOW;

        private static HideAlerts instance;

        private readonly HashSet<string> hidden = new HashSet<string>();
        private readonly List<string> hiddenOrder = new List<string>();
        private readonly List<Notification> held = new List<Notification>();
        private readonly HashSet<Notification> dismissed = new HashSet<Notification>();
        private readonly List<Notification> scratch = new List<Notification>();
        private bool loaded;
        /// <summary>True while this feature itself takes notifications off the list, so the removal keeps them held.</summary>
        private bool moving;

        public HideAlerts()
        {
            instance = this;
            ForgetOnSceneLoad(() =>
            {
                held.Clear();
                dismissed.Clear();
            });
        }

        public override string Id => "HideAlerts";

        public override bool IsWanted(Options options) => options.HideAlerts;

        /// <summary>The feature is on: the lists offer dismiss and hide.</summary>
        internal static bool On => instance != null && instance.Active;

        /// <summary>The hidden kinds, in the order they were hidden.</summary>
        internal static IReadOnlyList<string> Hidden
        {
            get
            {
                instance?.EnsureLoaded();
                return instance != null ? instance.hiddenOrder : (IReadOnlyList<string>)Array.Empty<string>();
            }
        }

        internal static bool IsHidden(string title)
        {
            if (!On)
            {
                return false;
            }
            instance.EnsureLoaded();
            return instance.hidden.Contains(title);
        }

        /// <summary>Raised when the hidden kinds change (the desktop line and the Deck list redraw).</summary>
        internal static event System.Action Changed;

        /// <summary>Crossed eye, for the hide buttons.</summary>
        internal static Sprite EyeSlash => UiGlyphs.Make("GtEyeSlash", p =>
        {
            p.Arc(8f, 14.5f, 9f, 225f, 315f, 1.6f);
            p.Arc(8f, 1.5f, 9f, 45f, 135f, 1.6f);
            p.Disc(8f, 8f, 2.2f);
            p.Line(3f, 13.5f, 13f, 2.5f, 1.7f);
        }, 48);

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(NotificationScreen), nameof(NotificationScreen.AddNotification)),
                nameof(AddNotification_Prefix), "NotificationScreen.AddNotification");
            Postfix(AccessTools.Method(typeof(NotificationScreen), nameof(NotificationScreen.AddNotification)),
                nameof(AddNotification_Postfix), "NotificationScreen.AddNotification");
            Prefix(AccessTools.Method(typeof(NotificationScreen), nameof(NotificationScreen.RemoveNotification)),
                nameof(RemoveNotification_Prefix), "NotificationScreen.RemoveNotification");
            Prefix(AccessTools.Method(typeof(ScheduleManager), nameof(ScheduleManager.PlayScheduleAlarm)),
                nameof(PlayScheduleAlarm_Prefix), "ScheduleManager.PlayScheduleAlarm");
        }

        /// <summary>
        /// Reads the hidden kinds. The first time, the old "Hide the Long Commutes alert" option (on by default) becomes a
        /// hidden kind; this needs the game's texts, so it waits for the first use in a colony.
        /// </summary>
        private void EnsureLoaded()
        {
            if (loaded)
            {
                return;
            }
            loaded = true;
            Options options = Options.Instance;
            if (options.HiddenAlerts == null)
            {
                options.HiddenAlerts = new List<string>();
            }
            Read(options.HiddenAlerts);
            if (!options.HiddenAlertsSeeded)
            {
                options.HiddenAlertsSeeded = true;
                string commutes = string.Format(STRINGS.UI.ENDOFDAYREPORT.TRAVELTIMEWARNING.WARNING_TITLE);
                if (options.NoLongCommutes && hidden.Add(commutes))
                {
                    hiddenOrder.Add(commutes);
                }
                Save();
            }
        }

        private void Read(List<string> saved)
        {
            hidden.Clear();
            hiddenOrder.Clear();
            foreach (string title in saved)
            {
                if (!string.IsNullOrEmpty(title) && hidden.Add(title))
                {
                    hiddenOrder.Add(title);
                }
            }
        }

        private void Save()
        {
            Options.Instance.HiddenAlerts = new List<string>(hiddenOrder);
            POptions.WriteSettings(Options.Instance);
        }

        private bool Holds(Notification n)
        {
            if (!Active || n == null)
            {
                return false;
            }
            EnsureLoaded();
            return dismissed.Contains(n) || hidden.Contains(n.titleText);
        }

        // ---- Patches ----------------------------------------------------------------------------

        private static bool AddNotification_Prefix(Notification notification)
        {
            try
            {
                if (!instance.Holds(notification))
                {
                    return true;
                }
                if (!instance.held.Contains(notification))
                {
                    instance.held.Add(notification);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("HideAlerts.AddNotification", e);
                return true;
            }
        }

        /// <summary>A schedule's alert comes with a chime the alert list knows nothing of: hidden, neither is wanted.</summary>
        private static bool PlayScheduleAlarm_Prefix(Schedule schedule, ScheduleBlock block)
        {
            try
            {
                if (!instance.Active)
                {
                    return true;
                }
                instance.EnsureLoaded();
                return !instance.hidden.Contains(string.Format(STRINGS.MISC.NOTIFICATIONS.SCHEDULE_CHANGED.NAME, schedule.name, block.name));
            }
            catch (Exception e)
            {
                Log.WarnOnce("HideAlerts.PlayScheduleAlarm", e);
                return true;
            }
        }

        private static void AddNotification_Postfix(NotificationScreen __instance, Notification notification)
        {
            try
            {
                if (instance.Active && notification != null)
                {
                    HideAlertsHud.Decorate(__instance, notification.titleText);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("HideAlerts.Decorate", e);
            }
        }

        private static void RemoveNotification_Prefix(Notification notification)
        {
            try
            {
                if (!instance.moving && notification != null && instance.held.Count > 0 && instance.held.Remove(notification))
                {
                    instance.dismissed.Remove(notification);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("HideAlerts.RemoveNotification", e);
            }
        }

        // ---- Actions ----------------------------------------------------------------------------

        /// <summary>The alerts of this kind leave the list until the game raises one again. Messages are read and closed, as the game's own × does.</summary>
        internal static void Dismiss(string title)
        {
            if (On)
            {
                instance.TakeOff(title, dismiss: true);
            }
        }

        /// <summary>This kind never shows again until <see cref="Show"/>.</summary>
        internal static void Hide(string title)
        {
            if (!On || string.IsNullOrEmpty(title))
            {
                return;
            }
            instance.EnsureLoaded();
            if (instance.hidden.Add(title))
            {
                instance.hiddenOrder.Add(title);
                instance.Save();
            }
            instance.TakeOff(title, dismiss: false);
            Changed?.Invoke();
        }

        /// <summary>A hidden kind shows again, with its alerts that are still current.</summary>
        internal static void Show(string title)
        {
            if (instance == null || !instance.hidden.Remove(title))
            {
                return;
            }
            instance.hiddenOrder.Remove(title);
            instance.Save();
            instance.PutBack(title);
            Changed?.Invoke();
        }

        private void TakeOff(string title, bool dismiss)
        {
            NotificationScreen screen = NotificationScreen.Instance;
            if (screen == null || title == null || !screen.entriesByMessage.TryGetValue(title, out NotificationScreen.Entry entry) || entry == null)
            {
                return;
            }
            scratch.Clear();
            scratch.AddRange(entry.notifications);
            moving = true;
            try
            {
                foreach (Notification n in scratch)
                {
                    if (dismiss && n.Type == NotificationType.Messages)
                    {
                        if (n is MessageNotification message && Messenger.Instance != null)
                        {
                            Messenger.Instance.RemoveMessage(message.message);
                        }
                        n.Clear();
                        continue;
                    }
                    screen.RemoveNotification(n);
                    if (!held.Contains(n))
                    {
                        held.Add(n);
                    }
                    if (dismiss)
                    {
                        dismissed.Add(n);
                    }
                }
            }
            finally
            {
                moving = false;
                scratch.Clear();
            }
        }

        /// <summary>Puts back the held alerts of one kind (null: all of them), unless still hidden or dismissed.</summary>
        private void PutBack(string title)
        {
            NotificationScreen screen = NotificationScreen.Instance;
            if (screen == null || held.Count == 0)
            {
                return;
            }
            scratch.Clear();
            foreach (Notification n in held)
            {
                if (n != null && (title == null || n.titleText == title) && (title == null || !dismissed.Contains(n)))
                {
                    scratch.Add(n);
                }
            }
            foreach (Notification n in scratch)
            {
                held.Remove(n);
                dismissed.Remove(n);
                screen.AddNotification(n);
            }
            scratch.Clear();
        }

        // ---- Live toggle ------------------------------------------------------------------------

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                EnsureLoaded();
                foreach (string title in hiddenOrder)
                {
                    TakeOff(title, dismiss: false);
                }
            }
            else
            {
                PutBack(null);
            }
            HideAlertsHud.Refresh();
            Changed?.Invoke();
        }

        public override void OnOptionsChanged()
        {
            // The options dialog rewrites the settings file; pick the hidden kinds up again in case they differ.
            if (!loaded || Options.Instance.HiddenAlerts == null || !Options.Instance.HiddenAlertsSeeded)
            {
                return;
            }
            HashSet<string> latest = new HashSet<string>(Options.Instance.HiddenAlerts);
            if (latest.SetEquals(hidden))
            {
                return;
            }
            List<string> shown = new List<string>();
            foreach (string title in hiddenOrder)
            {
                if (!latest.Contains(title))
                {
                    shown.Add(title);
                }
            }
            Read(Options.Instance.HiddenAlerts);
            if (Active)
            {
                foreach (string title in shown)
                {
                    PutBack(title);
                }
                foreach (string title in hiddenOrder)
                {
                    TakeOff(title, dismiss: false);
                }
            }
            HideAlertsHud.Refresh();
            Changed?.Invoke();
        }
    }
}
