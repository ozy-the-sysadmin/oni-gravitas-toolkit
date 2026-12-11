using System;
using System.Collections.Generic;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player mute the alerts of a kind of building: its notifications, the status icons
    /// floating over it, and its damage bar. Typical use: ruins and other points of interest that
    /// report "broken" or "flooded" forever.
    ///
    /// A rule is a building type (prefab id) and applies to every building of that type, in every
    /// colony. Rules live in the mod's settings file, so nothing is added to save files. The player
    /// adds or removes a rule with a button on a selected building; the button only appears on a
    /// building that has something to mute, or whose type is already muted.
    ///
    /// Only what is shown is muted. The building keeps its status items (they stay listed in its
    /// details panel and in hover cards) and the game's logic is untouched:
    ///  - Notifier.Add is where an object posts a notification; it is skipped for a muted type, and the
    ///    notification kept so unmuting can post it again (states and status items post theirs only once,
    ///    on entry). Notifications already on screen when a type is muted are taken down the same way.
    ///  - Game.AddStatusItem is where a status item's world icon is registered with the renderer
    ///    (StatusItemGroup.AddStatusItem calls it); it is skipped for a muted type. The matching
    ///    removal already tolerates an icon that was never registered.
    ///  - BuildingHP.SMInstance.ShowProgressBar creates the damage bar; it is forced to "hide".
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:notification_exclamation", IdeaBy = "Aze", IdeaMod = "Suppress Notifications")]
    internal sealed class MuteAlerts : Feature
    {
        private const string ButtonIcon = "action_building_disabled";
        private const float ButtonSortOrder = 12f;

        private static LocString MuteText = "Mute Alerts";
        private static LocString MuteTooltip = "Hide the notifications, status icons and damage bar of every {0}.";
        private static LocString UnmuteText = "Unmute Alerts";
        private static LocString UnmuteTooltip = "Show the notifications, status icons and damage bar of every {0} again.";

        private static MuteAlerts instance;

        private readonly HashSet<string> muted = new HashSet<string>();
        private readonly List<KIconButtonMenu.ButtonInfo> buttonList = new List<KIconButtonMenu.ButtonInfo>(1);

        /// <summary>
        /// Notifications a muted building posted (or had on screen when it was muted), kept so that unmuting can show
        /// them again. Most are owned by a state machine state (ToggleNotification) or a status item, which only post
        /// them once, on entry; the owner's Notifier.Remove drops them from here.
        /// </summary>
        private readonly Dictionary<Notification, Notifier> suppressed = new Dictionary<Notification, Notifier>();
        private readonly List<Notification> notificationScratch = new List<Notification>();

        /// <summary>True while alerts are being put back, so the patches below let them through.</summary>
        private bool restoring;

        public MuteAlerts()
        {
            instance = this;
        }

        public override string Id => "MuteAlerts";

        public override string[] ConflictingMods => new[] { "Aze.SuppressNotifications" };

        public override bool IsWanted(Options options) => options.MuteAlerts;

        protected override void InstallPatches()
        {
            LoadRules(muted);
            ForgetOnSceneLoad(suppressed.Clear);
            Prefix(AccessTools.Method(typeof(Notifier), nameof(Notifier.Add)),
                nameof(Notifier_Add_Prefix), "Notifier.Add");
            Prefix(AccessTools.Method(typeof(Notifier), nameof(Notifier.Remove)),
                nameof(Notifier_Remove_Prefix), "Notifier.Remove");
            Prefix(AccessTools.Method(typeof(Game), nameof(Game.AddStatusItem)),
                nameof(Game_AddStatusItem_Prefix), "Game.AddStatusItem");
            Prefix(AccessTools.Method(typeof(BuildingHP.SMInstance), nameof(BuildingHP.SMInstance.ShowProgressBar)),
                nameof(ShowProgressBar_Prefix), "BuildingHP.SMInstance.ShowProgressBar");
            Postfix(AccessTools.Method(typeof(UserMenu), nameof(UserMenu.AppendToScreen)),
                nameof(AppendToScreen_Postfix), "UserMenu.AppendToScreen");
        }

        private static void LoadRules(HashSet<string> into)
        {
            into.Clear();
            List<string> saved = Options.Instance.MutedBuildings;
            if (saved != null)
            {
                foreach (string id in saved)
                {
                    if (!string.IsNullOrEmpty(id))
                    {
                        into.Add(id);
                    }
                }
            }
        }

        private bool IsMuted(GameObject go)
        {
            if (!Active || restoring || muted.Count == 0 || go == null)
            {
                return false;
            }
            KPrefabID prefab = go.GetComponent<KPrefabID>();
            return prefab != null && muted.Contains(prefab.PrefabTag.Name);
        }

        // ---- Patches ----------------------------------------------------------------------------

        private static bool Notifier_Add_Prefix(Notifier __instance, Notification notification)
        {
            try
            {
                if (!instance.IsMuted(__instance.gameObject))
                {
                    return true;
                }
                if (notification != null && notification.Notifier == null)
                {
                    instance.suppressed[notification] = __instance;
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("MuteAlerts.Notifier.Add", e);
                return true;
            }
        }

        // The owner withdrew the notification (its state ended): nothing to show again on unmute.
        private static void Notifier_Remove_Prefix(Notification notification)
        {
            try
            {
                if (notification != null && instance.suppressed.Count > 0)
                {
                    instance.suppressed.Remove(notification);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MuteAlerts.Notifier.Remove", e);
            }
        }

        private static bool Game_AddStatusItem_Prefix(Transform transform)
        {
            try
            {
                return transform == null || !instance.IsMuted(transform.gameObject);
            }
            catch (Exception e)
            {
                Log.WarnOnce("MuteAlerts.Game.AddStatusItem", e);
                return true;
            }
        }

        private static void ShowProgressBar_Prefix(BuildingHP.SMInstance __instance, ref bool show)
        {
            try
            {
                if (show && __instance.master != null && instance.IsMuted(__instance.master.gameObject))
                {
                    show = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MuteAlerts.ShowProgressBar", e);
            }
        }

        // The game has just collected the selected object's buttons into the screen; add ours after them.
        private static void AppendToScreen_Postfix(GameObject go, UserMenuScreen screen)
        {
            try
            {
                if (instance.Active && go != null && screen != null)
                {
                    instance.AddButton(go, screen);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MuteAlerts.AppendToScreen", e);
            }
        }

        // ---- The button -------------------------------------------------------------------------

        private void AddButton(GameObject go, UserMenuScreen screen)
        {
            BuildingComplete building = go.GetComponent<BuildingComplete>();
            if (building == null || building.Def == null)
            {
                return;
            }
            string prefabId = building.Def.PrefabID;
            bool isMuted = muted.Contains(prefabId);
            if (!isMuted && !HasAlerts(go))
            {
                return;
            }
            string name = go.GetProperName();
            buttonList.Clear();
            buttonList.Add(new KIconButtonMenu.ButtonInfo(
                ButtonIcon,
                isMuted ? UnmuteText : MuteText,
                () => ToggleRule(prefabId, go),
                tooltipText: string.Format(isMuted ? UnmuteTooltip : MuteTooltip, name)));
            screen.AddButtons(buttonList);
        }

        /// <summary>Whether the object currently shows something this feature can mute.</summary>
        private static bool HasAlerts(GameObject go)
        {
            BuildingHP hp = go.GetComponent<BuildingHP>();
            if (hp != null && hp.NeedsRepairs)
            {
                return true;
            }
            KSelectable selectable = go.GetComponent<KSelectable>();
            StatusItemGroup items = selectable != null ? selectable.GetStatusItemGroup() : null;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    StatusItemGroup.Entry entry = items[i];
                    if (entry.notification != null || (entry.item != null && entry.item.ShouldShowIcon()))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void ToggleRule(string prefabId, GameObject selected)
        {
            try
            {
                if (muted.Remove(prefabId))
                {
                    ApplyToExisting(prefabId, hide: false);
                }
                else
                {
                    muted.Add(prefabId);
                    ApplyToExisting(prefabId, hide: true);
                }
                Options.Instance.MutedBuildings = new List<string>(muted);
                POptions.WriteSettings(Options.Instance);
                if (Game.Instance != null && selected != null)
                {
                    Game.Instance.userMenu.Refresh(selected);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MuteAlerts.ToggleRule", e);
            }
        }

        // ---- Applying a change to buildings that already exist ----------------------------------

        protected override void OnActiveChanged()
        {
            ApplyToExisting(null, hide: Active);
        }

        public override void OnOptionsChanged()
        {
            // The options dialog rewrites the settings file; pick the rules up again in case they differ.
            HashSet<string> latest = new HashSet<string>();
            LoadRules(latest);
            if (latest.SetEquals(muted))
            {
                return;
            }
            if (Active)
            {
                ApplyToExisting(null, hide: false);
            }
            muted.Clear();
            muted.UnionWith(latest);
            if (Active)
            {
                ApplyToExisting(null, hide: true);
            }
        }

        /// <summary>Hides or restores the alerts of the existing buildings of one muted type (null: of every muted type).</summary>
        private void ApplyToExisting(string prefabId, bool hide)
        {
            if (Game.Instance == null || (prefabId == null && muted.Count == 0))
            {
                return;
            }
            restoring = !hide;
            try
            {
                foreach (BuildingComplete building in Components.BuildingCompletes.Items)
                {
                    if (building == null || building.Def == null)
                    {
                        continue;
                    }
                    string id = building.Def.PrefabID;
                    if (Matches(id, prefabId))
                    {
                        ApplyTo(building.gameObject, hide);
                    }
                }
                if (hide)
                {
                    HideNotifications(prefabId);
                }
                else
                {
                    RestoreNotifications(prefabId);
                }
            }
            finally
            {
                restoring = false;
            }
        }

        /// <summary>The given type, or (null) any muted type.</summary>
        private bool Matches(string id, string prefabId)
        {
            return prefabId != null ? id == prefabId : muted.Contains(id);
        }

        private bool Matches(Notifier notifier, string prefabId)
        {
            KPrefabID prefab = notifier != null ? notifier.GetComponent<KPrefabID>() : null;
            return prefab != null && Matches(prefab.PrefabTag.Name, prefabId);
        }

        /// <summary>Takes the notifications of the matching buildings off the screen, remembering them for unmuting.</summary>
        private void HideNotifications(string prefabId)
        {
            NotificationManager manager = NotificationManager.Instance;
            if (manager == null)
            {
                return;
            }
            notificationScratch.Clear();
            CollectNotifications(manager.notifications, prefabId);
            CollectNotifications(manager.pendingNotifications, prefabId);
            foreach (Notification notification in notificationScratch)
            {
                Notifier notifier = notification.Notifier;
                if (notifier != null)
                {
                    notifier.Remove(notification);
                    suppressed[notification] = notifier;
                }
            }
            notificationScratch.Clear();
        }

        private void CollectNotifications(List<Notification> list, string prefabId)
        {
            if (list == null)
            {
                return;
            }
            foreach (Notification notification in list)
            {
                if (notification != null && Matches(notification.Notifier, prefabId) && !notificationScratch.Contains(notification))
                {
                    notificationScratch.Add(notification);
                }
            }
        }

        /// <summary>Puts back the notifications of the matching buildings that are still current.</summary>
        private void RestoreNotifications(string prefabId)
        {
            if (suppressed.Count == 0)
            {
                return;
            }
            notificationScratch.Clear();
            foreach (KeyValuePair<Notification, Notifier> pair in suppressed)
            {
                // A destroyed building's notifications are dropped; the others wait for their own type.
                if (pair.Value == null || Matches(pair.Value, prefabId))
                {
                    notificationScratch.Add(pair.Key);
                }
            }
            foreach (Notification notification in notificationScratch)
            {
                Notifier notifier = suppressed[notification];
                suppressed.Remove(notification);
                if (notifier != null)
                {
                    notifier.Add(notification);
                }
            }
            notificationScratch.Clear();
        }

        private static void ApplyTo(GameObject go, bool hide)
        {
            KSelectable selectable = go.GetComponent<KSelectable>();
            StatusItemGroup items = selectable != null ? selectable.GetStatusItemGroup() : null;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    StatusItemGroup.Entry entry = items[i];
                    if (entry.item != null && entry.item.ShouldShowIcon())
                    {
                        if (hide)
                        {
                            Game.Instance.RemoveStatusItem(go.transform, entry.item);
                        }
                        else
                        {
                            Game.Instance.AddStatusItem(go.transform, entry.item);
                            Game.Instance.SetStatusItemOffset(go.transform, items.offset);
                        }
                    }
                }
            }
            BuildingHP hp = go.GetComponent<BuildingHP>();
            if (hp != null && hp.smi != null)
            {
                if (hide)
                {
                    hp.smi.ShowProgressBar(false);
                }
                else if (hp.smi.IsInsideState(hp.smi.sm.damaged) || hp.smi.IsInsideState(hp.smi.sm.healthy.imperfect))
                {
                    // The states that show the bar do so only on entry; a broken building would otherwise stay without it.
                    hp.smi.ShowProgressBar(true);
                }
            }
        }
    }
}
