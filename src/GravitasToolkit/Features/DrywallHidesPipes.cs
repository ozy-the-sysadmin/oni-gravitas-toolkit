using System;
using System.Collections.Generic;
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
    /// still behind automation gates and every ordinary building; or, when only pipes and rails are to be hidden, between
    /// SolidConduitBridges (9) and Wires (10). Nothing but the drawing depth changes;
    /// the building's object layer, and so everything gameplay, is untouched.
    ///
    /// What the game draws on a wall, or tucks behind a wire, would then vanish behind the Drywall, so the
    /// feature brings it forward to GasFront (17), just behind ordinary buildings: Sticker Bombs (spawned at
    /// the Gas depth, 2), food splats from food fights (Backwall layer), sleeping slugs plugged into a wire or
    /// pipe (ConduitSleepStates puts them on layer 2 to 9) and the rocket launch pad's tower (Backwall depth).
    /// Sticker Bombs and splats keep their depth in the save, so they are put back while a save is written.
    /// Drywall can already be built in a tile's cell (Mesh Tile, Airflow Tile, any tile) in the base game.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:ExteriorWall|sprite:overlay_liquidvent",
        IdeaBy = "Skyrunner, Rafael Pierangeli", IdeaMod = "Drywall Hides Pipes, Drywall Not Hide Sticker And PlugSlug")]
    internal sealed class DrywallHidesPipes : Feature
    {
        private const string DrywallId = "ExteriorWall";
        private const string TowerRowName = "LaunchPadTowerRow";
        private const Grid.SceneLayer OverDrywall = Grid.SceneLayer.GasFront;

        private static DrywallHidesPipes instance;

        // Sticker Bombs and food splats, with the depth the game gave each.
        private static readonly Dictionary<KBatchedAnimController, float> decals = new Dictionary<KBatchedAnimController, float>();

        // Slugs that fell asleep plugged in, with the layer the game gave each.
        private static readonly Dictionary<KBatchedAnimController, Grid.SceneLayer> sleepers = new Dictionary<KBatchedAnimController, Grid.SceneLayer>();

        private static readonly List<KBatchedAnimController> gone = new List<KBatchedAnimController>();

        public DrywallHidesPipes()
        {
            instance = this;
        }

        public override string Id => "DrywallHidesPipes";

        public override string[] ConflictingMods => new[] { "1872105871.Steam", "3803709010.Steam" };

        public override bool IsWanted(Options options) => options.DrywallHidesPipes;

        private static float WallZ => Options.Instance.DrywallHidesPipesWhat == DrywallCover.PipesAndRails
            ? Between(Grid.SceneLayer.SolidConduitBridges, Grid.SceneLayer.Wires)
            : Between(Grid.SceneLayer.LogicWires, Grid.SceneLayer.LogicGates);

        private static float Between(Grid.SceneLayer back, Grid.SceneLayer front) => (Grid.GetLayerZ(back) + Grid.GetLayerZ(front)) * 0.5f;

        /// <summary>The depth last given to the walls, so another option's change does not go over them again.</summary>
        private float appliedZ = float.NaN;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingComplete), nameof(BuildingComplete.OnSpawn)),
                nameof(OnSpawn_Postfix), "BuildingComplete.OnSpawn");
            Postfix(AccessTools.Method(typeof(StickerBomb), nameof(StickerBomb.OnSpawn)), nameof(Decal_OnSpawn_Postfix), "StickerBomb.OnSpawn");
            Postfix(AccessTools.Method(typeof(SplatWorkable), nameof(SplatWorkable.OnSpawn)), nameof(Decal_OnSpawn_Postfix), "SplatWorkable.OnSpawn");
            Postfix(AccessTools.Method(typeof(ConduitSleepStates), nameof(ConduitSleepStates.GetSleepingLayer)),
                nameof(GetSleepingLayer_Postfix), "ConduitSleepStates.GetSleepingLayer");
            Postfix(AccessTools.Method(typeof(LaunchPad.LaunchPadTower), nameof(LaunchPad.LaunchPadTower.AddTowerRow)),
                nameof(AddTowerRow_Postfix), "LaunchPad.LaunchPadTower.AddTowerRow");
            BracketSave(() => ApplyToMoved(false), () => ApplyToMoved(instance.Active));
            ForgetOnSceneLoad(() =>
            {
                decals.Clear();
                sleepers.Clear();
            });
        }

        public override void OnOptionsChanged()
        {
            if (Active && WallZ != appliedZ)
            {
                ApplyToWalls();
            }
        }

        private void ApplyToWalls()
        {
            float z = WallZ;
            appliedZ = z;
            foreach (BuildingComplete building in Components.BuildingCompletes.Items)
            {
                if (IsDrywall(building))
                {
                    SetZ(building.gameObject, Active ? z : Grid.GetLayerZ(building.Def.SceneLayer));
                }
            }
        }

        protected override void OnActiveChanged()
        {
            ApplyToWalls();
            foreach (LaunchPad pad in Components.LaunchPads.Items)
            {
                ApplyToTower(pad, Active);
            }
            ApplyToMoved(Active);
        }

        // OnSpawn is the last place the game writes the building's position (from its def's scene layer).
        private static void OnSpawn_Postfix(BuildingComplete __instance)
        {
            try
            {
                if (instance.Active && IsDrywall(__instance))
                {
                    SetZ(__instance.gameObject, WallZ);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DrywallHidesPipes.OnSpawn", e);
            }
        }

        // Recorded while off too, so turning the option on in game moves those already there.
        private static void Decal_OnSpawn_Postfix(KMonoBehaviour __instance)
        {
            try
            {
                KBatchedAnimController anim = __instance.GetComponent<KBatchedAnimController>();
                if (anim == null)
                {
                    return;
                }
                decals[anim] = anim.transform.GetPosition().z;
                if (instance.Active)
                {
                    ApplyToDecal(anim, decals[anim], true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DrywallHidesPipes.Decal", e);
            }
        }

        private static void GetSleepingLayer_Postfix(ConduitSleepStates.Instance smi, ref Grid.SceneLayer __result)
        {
            try
            {
                sleepers[smi.animController] = __result;
                if (instance.Active)
                {
                    __result = OverDrywall;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DrywallHidesPipes.Sleep", e);
            }
        }

        private static void AddTowerRow_Postfix(LaunchPad.LaunchPadTower __instance)
        {
            try
            {
                if (instance.Active)
                {
                    ApplyToTower(__instance.pad, true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DrywallHidesPipes.Tower", e);
            }
        }

        private static bool IsDrywall(BuildingComplete building)
        {
            return building != null && building.Def != null && building.Def.PrefabID == DrywallId;
        }

        private static void ApplyToDecal(KBatchedAnimController anim, float gameZ, bool overDrywall)
        {
            SetZ(anim.gameObject, overDrywall ? Mathf.Min(gameZ, Grid.GetLayerZ(OverDrywall)) : gameZ);
        }

        // Sticker Bombs, splats and plugged-in sleeping slugs, in front of the Drywall or back where the game put them.
        private static void ApplyToMoved(bool overDrywall)
        {
            gone.Clear();
            foreach (KeyValuePair<KBatchedAnimController, float> decal in decals)
            {
                if (decal.Key == null)
                {
                    gone.Add(decal.Key);
                }
                else
                {
                    ApplyToDecal(decal.Key, decal.Value, overDrywall);
                }
            }
            foreach (KBatchedAnimController anim in gone)
            {
                decals.Remove(anim);
            }
            gone.Clear();
            foreach (KeyValuePair<KBatchedAnimController, Grid.SceneLayer> sleeper in sleepers)
            {
                KBatchedAnimController anim = sleeper.Key;
                if (anim == null || (anim.sceneLayer != sleeper.Value && anim.sceneLayer != OverDrywall))
                {
                    // Destroyed, or awake again (the sleep state's exit puts it back on Creatures).
                    gone.Add(anim);
                }
                else
                {
                    anim.SetSceneLayer(overDrywall ? OverDrywall : sleeper.Value);
                }
            }
            foreach (KBatchedAnimController anim in gone)
            {
                sleepers.Remove(anim);
            }
            gone.Clear();
        }

        // The tower's rows are children the pad makes at run time (LaunchPad.LaunchPadTower.AddTowerRow), never saved.
        private static void ApplyToTower(LaunchPad pad, bool overDrywall)
        {
            float z = Grid.GetLayerZ(overDrywall ? OverDrywall : Grid.SceneLayer.Backwall);
            foreach (Transform child in pad.transform)
            {
                if (child.name == TowerRowName)
                {
                    SetZ(child.gameObject, z);
                }
            }
        }

        private static void SetZ(GameObject go, float z)
        {
            Vector3 position = go.transform.GetPosition();
            if (position.z == z)
            {
                return;
            }
            position.z = z;
            go.transform.SetPosition(position);
            // Sprites are drawn in batches keyed by z; make the object join the batch for its new depth
            // (the same step KBatchedAnimController.SetSceneLayer takes).
            KBatchedAnimController anim = go.GetComponent<KBatchedAnimController>();
            if (anim != null)
            {
                anim.ValidateRegistration();
            }
        }
    }
}
