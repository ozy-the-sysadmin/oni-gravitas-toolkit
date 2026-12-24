using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A click on the "New Printables are available" alert opens the Printables window (<see cref="ImmigrantScreen"/>)
    /// where the player is, as the button of the Printing Pod's side screen does, instead of moving the camera to the
    /// pod. The alert's click is one callback on its status item, wrapped once, so the game's list, the PC interface
    /// and the Deck's all follow. With no pod able to print, the game's own click runs.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "building:Headquarters")]
    internal sealed class OpenPrintables : Feature
    {
        private static OpenPrintables instance;

        public OpenPrintables()
        {
            instance = this;
        }

        public override string Id => "OpenPrintables";

        public override bool IsWanted(Options options) => options.OpenPrintables;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingStatusItems), nameof(BuildingStatusItems.CreateStatusItems)),
                nameof(CreateStatusItems_Postfix), "BuildingStatusItems.CreateStatusItems");
        }

        private static void CreateStatusItems_Postfix(BuildingStatusItems __instance)
        {
            try
            {
                StatusItem alert = __instance.NewDuplicantsAvailable;
                Notification.ClickCallback goToPod = alert.notificationClickCallback;
                alert.notificationClickCallback = data =>
                {
                    if (!TryOpen())
                    {
                        goToPod?.Invoke(data);
                    }
                };
            }
            catch (Exception e)
            {
                Log.WarnOnce("OpenPrintables.CreateStatusItems", e);
            }
        }

        private static bool TryOpen()
        {
            try
            {
                ImmigrantScreen screen = ImmigrantScreen.instance;
                if (!instance.Active || screen == null || !Immigration.Instance.ImmigrantsAvailable)
                {
                    return false;
                }
                if (screen.IsScreenActive())
                {
                    return true;
                }
                Telepad pod = Pod();
                if (pod == null)
                {
                    return false;
                }
                ImmigrantScreen.InitializeImmigrantScreen(pod);
                Game.Instance.Trigger((int)GameHashes.UIClear);
                return true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("OpenPrintables.Click", e);
                return false;
            }
        }

        /// <summary>Where the pick will be printed: the pod of the asteroid on screen, else the first that works.</summary>
        private static Telepad Pod()
        {
            Telepad first = null;
            List<Telepad> pods = Components.Telepads.Items;
            for (int i = 0; i < pods.Count; i++)
            {
                Telepad pod = pods[i];
                if (pod == null || pod.smi.IsColonyLost() || !pod.TryGetComponent(out Operational operational) || !operational.IsOperational)
                {
                    continue;
                }
                if (pod.GetMyWorldId() == ClusterManager.Instance.activeWorldId)
                {
                    return pod;
                }
                if (first == null)
                {
                    first = pod;
                }
            }
            return first;
        }
    }
}
