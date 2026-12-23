using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The game's "Cycle N report ready" notice (ReportManager.OnNightTime), raised every cycle, is not shown. It is
    /// stopped where the game takes a notification in, before the alert list and the management menu's displayer get
    /// it, so the PC interface's badge on Reports and the Deck's mark on Screens, which read those, stay quiet too.
    /// The report itself is untouched. <see cref="HideAlerts"/> cannot hide this notice: its title changes every cycle.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:OverviewUI_reports_icon")]
    internal sealed class QuietDailyReport : Feature
    {
        private static QuietDailyReport instance;

        public QuietDailyReport()
        {
            instance = this;
        }

        public override string Id => "QuietDailyReport";

        public override bool IsWanted(Options options) => options.QuietDailyReport;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(NotificationManager), nameof(NotificationManager.AddNotification)),
                nameof(AddNotification_Prefix), "NotificationManager.AddNotification");
        }

        protected override void OnActiveChanged()
        {
            NotificationManager manager = NotificationManager.Instance;
            if (!Active || manager == null)
            {
                return;
            }
            List<Notification> shown = manager.notifications.Concat(manager.pendingNotifications).Where(IsReport).ToList();
            foreach (Notification notification in shown)
            {
                manager.RemoveNotification(notification);
            }
        }

        private static bool IsReport(Notification notification)
        {
            return notification is ManagementMenuNotification menu && menu.targetMenu == global::Action.ManageReport;
        }

        private static bool AddNotification_Prefix(Notification notification)
        {
            try
            {
                return !instance.Active || !IsReport(notification);
            }
            catch (Exception e)
            {
                Log.WarnOnce("QuietDailyReport.AddNotification", e);
                return true;
            }
        }
    }
}
