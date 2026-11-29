using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Raises how far the camera can zoom out during normal play.
    ///
    /// The limit is CameraController's private maxOrthographicSize (20 by default). The game itself
    /// rewrites it through SetMaxOrthographicSize from several cutscenes, which end by putting a
    /// hard-coded 20 back, so the feature works on the setter instead of writing the field once:
    /// it remembers what the game asked for and applies the larger of that and the user's limit.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:zoom_out|sprite:action_follow_cam", IdeaBy = "Cairath", IdeaMod = "Bigger Camera Zoom Out")]
    internal sealed class ZoomOut : Feature
    {
        private static ZoomOut instance;

        /// <summary>The limit the game last asked for; what the camera goes back to when the feature is off.</summary>
        private float gameRequestedMax = 20f;

        public ZoomOut()
        {
            instance = this;
        }

        public override string Id => "ZoomOut";

        public override string[] ConflictingMods => new[] { "Cairath.BiggerCameraZoomOut" };

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(CameraController), nameof(CameraController.OnPrefabInit)),
                nameof(OnPrefabInit_Postfix), "CameraController.OnPrefabInit");
            Prefix(AccessTools.Method(typeof(CameraController), nameof(CameraController.SetMaxOrthographicSize)),
                nameof(SetMaxOrthographicSize_Prefix), "CameraController.SetMaxOrthographicSize");
        }

        public override bool IsWanted(Options options) => options.ZoomOut;

        private float EffectiveMax => Active ? Mathf.Max(gameRequestedMax, Options.Instance.ZoomOutMax) : gameRequestedMax;

        // The limit value may have changed even if the toggle did not.
        public override void OnOptionsChanged() => ApplyToCamera();

        protected override void OnActiveChanged() => ApplyToCamera();

        private void ApplyToCamera()
        {
            CameraController camera = CameraController.Instance;
            if (camera == null)
            {
                return;
            }
            camera.maxOrthographicSize = EffectiveMax;
            if (camera.targetOrthographicSize > EffectiveMax)
            {
                // Switched off, or the limit lowered, while zoomed out past it: bring the camera back in.
                camera.targetOrthographicSize = EffectiveMax;
            }
        }

        // A new CameraController is created for every loaded game; its field starts at the game's default.
        private static void OnPrefabInit_Postfix(CameraController __instance)
        {
            try
            {
                instance.gameRequestedMax = __instance.maxOrthographicSize;
                __instance.maxOrthographicSize = instance.EffectiveMax;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ZoomOut.OnPrefabInit", e);
            }
        }

        private static void SetMaxOrthographicSize_Prefix(ref float size)
        {
            try
            {
                instance.gameRequestedMax = size;
                size = instance.EffectiveMax;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ZoomOut.SetMaxOrthographicSize", e);
            }
        }
    }
}
