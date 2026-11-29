using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Draws Drywall in front of pipes, conveyor rails, power wires and automation wires, so plumbing
    /// built behind a wall is hidden in the normal view. Overlays still show it.
    ///
    /// Depth in this game is the z of an object's position: each Grid.SceneLayer is one z step, and a
    /// building is placed at the z of its BuildingDef.SceneLayer in BuildingComplete.OnPrefabInit and OnSpawn.
    /// Drywall sits on Backwall (1), behind every conduit layer (3 to 13). The feature moves each
    /// Drywall to a depth between LogicWires (13) and LogicGates (14): in front of all pipes and wires,
    /// still behind automation gates and every ordinary building. Nothing but the drawing depth changes;
    /// the building's object layer, and so everything gameplay, is untouched.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:ExteriorWall|sprite:overlay_liquidvent", IdeaBy = "Skyrunner", IdeaMod = "Drywall Hides Pipes")]
    internal sealed class DrywallHidesPipes : Feature
    {
        private const string DrywallId = "ExteriorWall";

        private static DrywallHidesPipes instance;

        public DrywallHidesPipes()
        {
            instance = this;
        }

        public override string Id => "DrywallHidesPipes";

        public override string[] ConflictingMods => new[] { "1872105871.Steam" };

        public override bool IsWanted(Options options) => options.DrywallHidesPipes;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingComplete), nameof(BuildingComplete.OnSpawn)),
                nameof(OnSpawn_Postfix), "BuildingComplete.OnSpawn");
        }

        protected override void OnActiveChanged()
        {
            // Walls that already exist in the loaded colony.
            foreach (BuildingComplete building in Components.BuildingCompletes.Items)
            {
                if (IsDrywall(building))
                {
                    SetDepth(building, Active);
                }
            }
        }

        // OnSpawn is the last place the game writes the building's position (from its def's scene layer).
        private static void OnSpawn_Postfix(BuildingComplete __instance)
        {
            try
            {
                if (instance.Active && IsDrywall(__instance))
                {
                    SetDepth(__instance, true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DrywallHidesPipes.OnSpawn", e);
            }
        }

        private static bool IsDrywall(BuildingComplete building)
        {
            return building != null && building.Def != null && building.Def.PrefabID == DrywallId;
        }

        private static void SetDepth(BuildingComplete building, bool inFrontOfPipes)
        {
            float z = inFrontOfPipes
                ? (Grid.GetLayerZ(Grid.SceneLayer.LogicWires) + Grid.GetLayerZ(Grid.SceneLayer.LogicGates)) * 0.5f
                : Grid.GetLayerZ(building.Def.SceneLayer);
            Vector3 position = building.transform.GetPosition();
            if (position.z == z)
            {
                return;
            }
            position.z = z;
            building.transform.SetPosition(position);
            // Sprites are drawn in batches keyed by z; make the wall join the batch for its new depth
            // (the same step KBatchedAnimController.SetSceneLayer takes).
            KBatchedAnimController anim = building.GetComponent<KBatchedAnimController>();
            if (anim != null)
            {
                anim.ValidateRegistration();
            }
        }
    }
}
