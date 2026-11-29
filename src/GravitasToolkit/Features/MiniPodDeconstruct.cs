using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Makes the Mini-Pod (ExobaseHeadquarters, Spaced Out) deconstructable so it can be moved.
    ///
    /// Telepad.OnPrefabInit forbids deconstruction for every telepad, the main Printing Pod included.
    /// The feature re-allows it for the Mini-Pod only. The building is already in the build menu and
    /// limited to one per asteroid, so it can be rebuilt elsewhere once the old one is gone.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:ExobaseHeadquarters|sprite:icon_action_deconstruct", Dlc = FeatureDlc.SpacedOut, IdeaBy = "Xengulai", IdeaMod = "Deconstructable Mini-Pod")]
    internal sealed class MiniPodDeconstruct : Feature
    {
        private const string MiniPodId = "ExobaseHeadquarters";

        private static MiniPodDeconstruct instance;

        public MiniPodDeconstruct()
        {
            instance = this;
        }

        public override string Id => "MiniPodDeconstruct";

        public override string[] ConflictingMods => new[] { "Xengulai.DeconstructableMiniPod" };

        public override bool IsWanted(Options options) => options.MiniPodDeconstruct;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Telepad), nameof(Telepad.OnPrefabInit)),
                nameof(OnPrefabInit_Postfix), "Telepad.OnPrefabInit");
        }

        protected override void OnActiveChanged()
        {
            // Pods that already exist in the loaded colony.
            foreach (Telepad telepad in Components.Telepads.Items)
            {
                SetAllowed(telepad, Active);
            }
        }

        private static void OnPrefabInit_Postfix(Telepad __instance)
        {
            try
            {
                if (instance.Active)
                {
                    SetAllowed(__instance, true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MiniPodDeconstruct.OnPrefabInit", e);
            }
        }

        private static void SetAllowed(Telepad telepad, bool allowed)
        {
            if (telepad == null)
            {
                return;
            }
            KPrefabID prefab = telepad.GetComponent<KPrefabID>();
            if (prefab == null || prefab.PrefabTag.Name != MiniPodId)
            {
                return;
            }
            Deconstructable deconstructable = telepad.GetComponent<Deconstructable>();
            if (deconstructable != null)
            {
                // Passing false also cancels a deconstruction that is already queued.
                deconstructable.SetAllowDeconstruction(allowed);
            }
        }
    }
}
