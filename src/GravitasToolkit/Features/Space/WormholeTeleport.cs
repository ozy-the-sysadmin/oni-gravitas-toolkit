using System;
using System.Collections.Generic;
using HarmonyLib;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Moves a rocket from a wormhole to its white hole without a "bad rocket path" stop. Rockets stop and notify when a
    /// revalidated path differs from the cached one (ClusterTraveler.stopAndNotifyWhenPathChanges), and the cached path
    /// would otherwise make the next step jump back beside the wormhole; so the traveller's cached path is replaced by the
    /// path from the white hole, computed after the white hole's surroundings are revealed. No fuel is burnt for the jump
    /// (only ClusterTraveler's own steps burn fuel). A one-way trip ends at the white hole; on a round trip the game has
    /// already pointed the rocket home when it reached the wormhole, so it flies home from there.
    /// </summary>
    internal static class WormholeTeleport
    {
        private static readonly AccessTools.FieldRef<ClusterTraveler, List<AxialI>> CachedPath = AccessTools.FieldRefAccess<ClusterTraveler, List<AxialI>>("m_cachedPath");
        private static readonly AccessTools.FieldRef<ClusterTraveler, AxialI> CachedDestination = AccessTools.FieldRefAccess<ClusterTraveler, AxialI>("m_cachedPathDestination");
        private static readonly AccessTools.FieldRef<ClusterTraveler, float> MovePotential = AccessTools.FieldRefAccess<ClusterTraveler, float>("m_movePotential");
        private static readonly AccessTools.FieldRef<ClusterTraveler, bool> PathDirty = AccessTools.FieldRefAccess<ClusterTraveler, bool>("m_isPathDirty");

        /// <summary>White hole surroundings revealed on arrival (as a travelling rocket peeks).</summary>
        private const int PeekRadius = 2;

        public static void Send(Clustercraft craft, AxialI entry, AxialI exit)
        {
            ClusterTraveler traveler = craft.GetComponent<ClusterTraveler>();
            RocketClusterDestinationSelector selector = craft.ModuleInterface.GetClusterDestinationSelector();
            if (traveler == null || selector == null)
            {
                return;
            }
            craft.Location = exit;
            SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>()?.RevealLocation(exit, 0, PeekRadius);
            if (selector.GetDestination() == entry)
            {
                // One-way trip: the rocket is at its destination now, which clears its path.
                selector.SetDestination(exit);
            }
            AxialI destination = selector.GetDestination();
            List<AxialI> path = destination == exit ? new List<AxialI>() : ClusterGrid.Instance.GetPath(exit, destination, selector);
            if (path == null)
            {
                // No way on from here (the route home crosses unrevealed space): stop at the white hole.
                selector.SetDestination(exit);
                destination = exit;
                path = new List<AxialI>();
            }
            CachedDestination(traveler) = destination;
            CachedPath(traveler) = path;
            PathDirty(traveler) = false;
            MovePotential(traveler) = 0f;
            Notify(craft);
            // AxialI has no ToString of its own.
            Log.Info("Wormholes: " + craft.Name + " went from " + entry.q + "," + entry.r + " to " + exit.q + "," + exit.r
                + ", heading to " + destination.q + "," + destination.r);
        }

        private static void Notify(Clustercraft craft)
        {
            if (NotificationManager.Instance == null)
            {
                return;
            }
            Notification notice = null;
            notice = new Notification(string.Format(WormholeText.CameOutFormat, craft.Name), NotificationType.Good, (list, d) => WormholeText.CameOutTooltip,
                expires: true, custom_click_callback: _ =>
                {
                    try
                    {
                        NotificationManager.Instance.RemoveNotification(notice);
                        if (craft != null && ClusterMapScreen.Instance != null)
                        {
                            if (!ManagementMenu.Instance.IsScreenOpen(ClusterMapScreen.Instance))
                            {
                                ManagementMenu.Instance.ToggleClusterMap();
                            }
                            ClusterMapScreen.Instance.SelectEntity(craft, frameDelay: true);
                        }
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("Wormholes.Notice", e);
                    }
                });
            NotificationManager.Instance.AddNotification(notice);
        }
    }
}
