using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// Stage C: placement. The tool itself needs no patch (it is added to PlayerController.tools when the first
    /// placement starts). Three patches, each a reference check while nothing is placing or finishing:
    /// PlayerController.DeactivateTool (our tool is being left: end the session before the next tool activates, as a
    /// tool's own OnDeactivateTool would), Constructable.FinishConstruction (prefix + finalizer: remember the site's
    /// settings) and BuildingDef.Build (postfix: the building that site became, whose settings are then applied
    /// once it has spawned).
    /// </summary>
    internal sealed partial class BlueprintsFeature
    {
        partial void InstallPlacementPatches()
        {
            Prefix(AccessTools.Method(typeof(PlayerController), nameof(PlayerController.DeactivateTool), new[] { typeof(InterfaceTool) }),
                nameof(PlayerControllerDeactivateToolPrefix), "PlayerController.DeactivateTool");
            System.Reflection.MethodBase finish = AccessTools.Method(typeof(Constructable), nameof(Constructable.FinishConstruction));
            Prefix(finish, nameof(FinishConstructionPrefix), "Constructable.FinishConstruction");
            Finalizer(finish, nameof(FinishConstructionFinalizer), "Constructable.FinishConstruction");
            Postfix(AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.Build),
                    new[] { typeof(int), typeof(Orientation), typeof(Storage), typeof(IList<Tag>), typeof(float), typeof(bool), typeof(float) }),
                nameof(BuildingDefBuildPostfix), "BuildingDef.Build");
        }

        partial void OnPlacementActiveChanged(bool active)
        {
            if (!active)
            {
                BlueprintPlacer.Instance.Shutdown();
            }
        }

        static partial void OnColonyUnloadedPlacement()
        {
            BlueprintPlacer.Instance.ForgetColony();
        }

        private static void PlayerControllerDeactivateToolPrefix(PlayerController __instance)
        {
            try
            {
                if (IsActive && BlueprintPlaceTool.Instance != null && __instance.ActiveTool == BlueprintPlaceTool.Instance)
                {
                    BlueprintPlacer.Instance.OnToolDeactivating();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.DeactivateTool", e);
            }
        }

        private static void FinishConstructionPrefix(Constructable __instance)
        {
            try
            {
                if (IsActive && __instance.reconstructableState != null)
                {
                    PendingSettings.BeginFinish(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.FinishConstruction", e);
            }
        }

        private static void FinishConstructionFinalizer()
        {
            PendingSettings.EndFinish();
        }

        private static void BuildingDefBuildPostfix(GameObject __result)
        {
            try
            {
                PendingSettings.Built(__result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Build", e);
            }
        }
    }
}
