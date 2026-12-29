using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// One notification each time a revealed geyser, vent or volcano comes out of dormancy, on any asteroid. It stays until
    /// it is clicked (which goes to the geyser) or dismissed, or until the geyser is dormant again.
    ///
    /// A geyser leaves <c>Geyser.States.dormant</c> for <c>pre_erupt</c> when its dormant time is over, and is not dormant
    /// again before its active period ends, so the pressure building between two eruptions posts nothing. Leaving the
    /// dormant state for any other state (removed, colony left) posts nothing either.
    /// Nothing is saved: a geyser that is already awake when the colony loads is no news.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:codexIconGeysers", Stage = FeatureStage.Beta)]
    internal sealed class GeyserNotice : Feature
    {
        private static LocString Title = "Active again: {0}";
        private static LocString ActiveFor = "It stays active for {0}.";
        private static LocString OnWorld = "It is on {0}.";
        private static LocString ClickHint = "Click to go to it.";

        private static GeyserNotice instance;

        /// <summary>The geyser whose dormant state just ended, and the frame it did: the next state is entered in the same one.</summary>
        private static Geyser leaving;
        private static int leavingFrame;

        private readonly Dictionary<Geyser, Notification> posted = new Dictionary<Geyser, Notification>();

        public GeyserNotice()
        {
            instance = this;
        }

        public override string Id => "GeyserNotice";

        public override bool IsWanted(Options options) => options.GeyserNotice;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Geyser.States), nameof(Geyser.States.InitializeStates)), nameof(InitializeStates_Postfix), "Geyser.States.InitializeStates");
            ForgetOnSceneLoad(() =>
            {
                posted.Clear();
                leaving = null;
            });
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                foreach (Notification notification in posted.Values)
                {
                    Clear(notification);
                }
                posted.Clear();
            }
        }

        private static void InitializeStates_Postfix(Geyser.States __instance)
        {
            __instance.dormant.Enter(smi => instance.Forget(smi.master));
            __instance.dormant.Exit(smi =>
            {
                leaving = smi.master;
                leavingFrame = Time.frameCount;
            });
            __instance.pre_erupt.Enter(smi =>
            {
                Geyser left = leaving;
                leaving = null;
                if (left == smi.master && leavingFrame == Time.frameCount)
                {
                    instance.Woke(left);
                }
            });
        }

        private void Woke(Geyser geyser)
        {
            try
            {
                int cell = Grid.PosToCell(geyser);
                if (!Active || Game.IsQuitting() || NotificationManager.Instance == null || !Grid.IsValidCell(cell) || !Grid.IsVisible(cell))
                {
                    return;
                }
                List<string> lines = new List<string>();
                WorldContainer world = DlcManager.FeatureClusterSpaceEnabled() ? geyser.GetMyWorld() : null;
                if (world != null)
                {
                    lines.Add(string.Format(OnWorld, world.GetProperName()));
                }
                // The game tells the periods of an analysed geyser only.
                if (geyser.TryGetComponent(out Studyable study) && study.Studied)
                {
                    lines.Add(string.Format(ActiveFor, GameUtil.GetFormattedCycles(geyser.configuration.GetYearOnDuration())));
                }
                lines.Add(ClickHint);
                Notification notification = new Notification(string.Format(Title, geyser.GetProperName()), NotificationType.Neutral, (list, data) => (string)data, string.Join("\n", lines),
                    expires: false, click_focus: geyser.transform, clear_on_click: true, show_dismiss_button: true);
                Forget(geyser);
                geyser.gameObject.AddOrGet<Notifier>().Add(notification);
                posted[geyser] = notification;
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserNotice.Woke", e);
            }
        }

        private void Forget(Geyser geyser)
        {
            try
            {
                if (posted.TryGetValue(geyser, out Notification notification))
                {
                    posted.Remove(geyser);
                    Clear(notification);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserNotice.Forget", e);
            }
        }

        private static void Clear(Notification notification)
        {
            if (notification.Notifier != null && NotificationManager.Instance != null)
            {
                notification.Clear();
            }
        }
    }
}
