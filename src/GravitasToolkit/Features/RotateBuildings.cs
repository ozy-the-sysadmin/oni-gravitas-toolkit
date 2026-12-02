using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player mirror, or for single-cell buildings rotate, buildings the game keeps in one orientation.
    ///
    /// The choice is made per building def just before BuildingLoader makes its prefabs (the only time
    /// PermittedRotations is read): a def the game left Unrotatable gets R360 when it is one cell placed Anywhere
    /// (sensors, switches, vents: their ports are at their own cell, so turning them changes only the art) and FlipH
    /// otherwise. FlipH is what the game itself gives some fifty buildings (Desalinator, Oil Refinery, Polymerizer):
    /// Rotatable mirrors the art, the footprint and every port with it. Left alone: tiles and doors, wires, pipes and
    /// rails (utilities), backwall objects, rocket modules and anything attached to another building, ladders and fire
    /// poles, the Printing Pods, and chained buildings (launch pads and their ports: ChainedBuilding finds its
    /// neighbours with unrotated offsets).
    ///
    /// The defs are changed whatever the option, so a building mirrored while the option was on keeps its orientation
    /// in a save loaded with the option off; at Neutral a Rotatable changes nothing. Only the build tool follows the
    /// option: off, it offers no rotation for the defs changed here and places them unturned. Removing the mod loads
    /// mirrored buildings unturned, which moves the ports and, for an even width, the footprint by one cell.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:Polymerizer|building:OilRefinery", IdeaBy = "Xengulai", IdeaMod = "Rotate Buildings")]
    internal sealed class RotateBuildings : Feature
    {
        private static RotateBuildings instance;

        /// <summary>Prefab ids of the defs this feature made rotatable.</summary>
        private static readonly HashSet<string> changed = new HashSet<string>();

        private static readonly HashSet<string> excludedIds = new HashSet<string>
        {
            LadderConfig.ID, LadderFastConfig.ID, FirePoleConfig.ID,
            HeadquartersConfig.ID, HijackedHeadquartersConfig.ID, ExobaseHeadquartersConfig.ID,
        };

        public RotateBuildings()
        {
            instance = this;
        }

        public override string Id => "RotateBuildings";

        public override string[] ConflictingMods => new[] { "2555723006.Steam", "1715709940.Steam" };

        public override bool IsWanted(Options options) => options.RotateBuildings;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.CanRotate)),
                nameof(CanRotate_Prefix), "BuildTool.CanRotate");
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.GetPermittedRotations)),
                nameof(GetPermittedRotations_Prefix), "BuildTool.GetPermittedRotations");
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.TryRotate)),
                nameof(TryRotate_Prefix), "BuildTool.TryRotate");
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.SetToolOrientation)),
                nameof(SetToolOrientation_Prefix), "BuildTool.SetToolOrientation");
            // Last: if a build tool patch above failed, the feature is broken and this one is skipped, so no def
            // becomes rotatable without a way to hold it back.
            Prefix(AccessTools.Method(typeof(BuildingLoader), nameof(BuildingLoader.CreateBuildingComplete)),
                nameof(CreateBuildingComplete_Prefix), "BuildingLoader.CreateBuildingComplete");
        }

        /// <summary>The rotation this feature gives the def, or null to leave it as it is.</summary>
        private static PermittedRotations? Choose(GameObject template, BuildingDef def)
        {
            if (def.PermittedRotations != PermittedRotations.Unrotatable || def.IsFoundation || def.isUtility || def.isKAnimTile
                || def.ObjectLayer != ObjectLayer.Building || def.AttachmentSlotTag.IsValid || excludedIds.Contains(def.PrefabID)
                || template.GetDef<ChainedBuilding.Def>() != null)
            {
                return null;
            }
            switch (def.BuildLocationRule)
            {
                case BuildLocationRule.Anywhere:
                    return def.WidthInCells == 1 && def.HeightInCells == 1 ? PermittedRotations.R360 : PermittedRotations.FlipH;
                case BuildLocationRule.OnFloor:
                case BuildLocationRule.OnCeiling:
                case BuildLocationRule.OnWall:
                    return PermittedRotations.FlipH;
                default:
                    return null;
            }
        }

        private static void CreateBuildingComplete_Prefix(GameObject go, BuildingDef def)
        {
            try
            {
                if (go == null || def == null || instance.ConflictWith != null)
                {
                    return;
                }
                PermittedRotations? rotations = Choose(go, def);
                if (rotations.HasValue)
                {
                    def.PermittedRotations = rotations.Value;
                    changed.Add(def.PrefabID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.CreateBuildingComplete", e);
            }
        }

        /// <summary>True while the option is off and the build tool holds a def made rotatable here: rotation is then withheld.</summary>
        private static bool HoldBack(BuildTool tool)
        {
            return !instance.Active && tool != null && tool.def != null && changed.Contains(tool.def.PrefabID);
        }

        private static bool CanRotate_Prefix(BuildTool __instance, ref bool __result)
        {
            try
            {
                if (HoldBack(__instance))
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.CanRotate", e);
            }
            return true;
        }

        private static bool GetPermittedRotations_Prefix(BuildTool __instance, ref PermittedRotations? __result)
        {
            try
            {
                if (HoldBack(__instance))
                {
                    __result = null;
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.GetPermittedRotations", e);
            }
            return true;
        }

        private static bool TryRotate_Prefix(BuildTool __instance)
        {
            try
            {
                return !HoldBack(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.TryRotate", e);
                return true;
            }
        }

        // "Copy building" passes the copied building's orientation; with the option off, place it unturned.
        private static void SetToolOrientation_Prefix(BuildTool __instance, ref Orientation orientation)
        {
            try
            {
                if (HoldBack(__instance))
                {
                    orientation = Orientation.Neutral;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.SetToolOrientation", e);
            }
        }
    }
}
