using System;
using HarmonyLib;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The UI: the Blueprints button in the tool row, the capture tool, the selector and the viewer (code in Ui\).
    /// Two patches, installed once; each body checks <see cref="BlueprintsFeature.IsActive"/> first. Nothing runs and
    /// nothing exists on screen while the selector and the viewer are closed.
    /// No hotkey: Shift+B is the sandbox Brush tool's default binding (the game's Global.cs, "Sandbox" context).
    /// </summary>
    internal sealed partial class BlueprintsFeature
    {
        partial void InstallUiPatches()
        {
            Postfix(AccessTools.Method(typeof(ToolMenu), nameof(ToolMenu.OnSpawn)), nameof(ToolMenuOnSpawnPostfix), "ToolMenu.OnSpawn");
            Prefix(AccessTools.Method(typeof(PlayerController), nameof(PlayerController.OnPrefabInit)), nameof(PlayerControllerOnPrefabInitPrefix), "PlayerController.OnPrefabInit");
        }

        partial void OnUiActiveChanged(bool active)
        {
            try
            {
                if (active)
                {
                    if (ToolMenu.Instance != null)
                    {
                        BpHost.CreateToolbarButton(ToolMenu.Instance);
                    }
                }
                else
                {
                    BpHost.CloseAll();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.ActiveChanged", e);
            }
        }

        static partial void OnColonyUnloadedUi()
        {
            BpHost.ForgetColony();
            BpCaptureTool.Forget();
            BpRoomTool.Forget();
        }

        private static void ToolMenuOnSpawnPostfix(ToolMenu __instance)
        {
            if (!IsActive)
            {
                return;
            }
            try
            {
                BpHost.CreateToolbarButton(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.ToolMenuOnSpawn", e);
            }
        }

        /// <summary>Our box tools are added whatever the option says (tools are created once per colony load), but they
        /// are only ever activated from the UI, which exists only while the feature is on.</summary>
        private static void PlayerControllerOnPrefabInitPrefix(PlayerController __instance)
        {
            try
            {
                BpCaptureTool.Register(__instance);
                BpRoomTool.Register(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.RegisterTool", e);
            }
        }
    }
}
