using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets a Transit Tube and a one-cell ladder (Ladder, Plastic Ladder, Fire Pole, or any ladder made
    /// with BuildingTemplates.CreateLadderDef) share a cell, built in either order.
    ///
    /// Both buildings use ObjectLayer.Building, which holds one object per cell; that is the only thing
    /// that keeps them apart. Every other part of each lives on its own layer: the tube network, its
    /// connections, its art and the tube entrances use TravelTubeTile, the ladder art and HasLadder use
    /// LadderTile, and navigation reads Grid.HasTube / HasLadder / HasPole. Ladders are also looked up on
    /// the building layer (climb speed, sounds, germs, tiling art, Climacophobic), tubes never are. So in
    /// a crossing the ladder keeps the building layer and the tube stays on its tile layer only:
    /// MarkArea skips the building layer for a tube under a ladder, and UnmarkArea hands the building
    /// layer to the other part when one part leaves.
    ///
    /// Navigation needs nothing: tube exits exist only at tube ends and tube entry only at a Transit Tube
    /// Access, so a Duplicant in the tube and one on the ladder cannot switch in a crossing cell.
    ///
    /// Placement: for a tube or ladder check, the other part is taken off the building layer for the
    /// length of the check (dictionary entry only, no event). Any other building placed in a crossing
    /// (a tile replacing the ladder, a door) is refused, since it would bury or block the tube.
    ///
    /// The tube in a crossing is drawn behind the ladder (BuildingBack instead of BuildingFront).
    ///
    /// The layer handling always runs, so crossings keep working with the option off; the option only
    /// allows new crossings. A save loaded without the mod keeps both parts working; the tube is drawn in
    /// front again and, if the tube spawns last, that ladder cell loses its climb speed and sounds until
    /// either part is rebuilt.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:TravelTube")]
    internal sealed class TubeCrossings : Feature
    {
        private const int BuildingLayer = (int)ObjectLayer.Building;
        private const int LadderLayer = (int)ObjectLayer.LadderTile;
        private const int TubeLayer = (int)ObjectLayer.TravelTubeTile;
        private const Grid.SceneLayer TubeBehindLadder = Grid.SceneLayer.BuildingBack;

        private static TubeCrossings instance;

        private static BuildingDef tubeDef;
        private static readonly Dictionary<BuildingDef, bool> ladderDefs = new Dictionary<BuildingDef, bool>();

        // The object taken off the building layer during one placement check, put back by the finalizer.
        private static int hiddenCell = -1;
        private static GameObject hiddenObject;

        public TubeCrossings()
        {
            instance = this;
        }

        public override string Id => "TubeCrossings";

        public override bool IsWanted(Options options) => options.TubeCrossings;

        protected override void InstallPatches()
        {
            Type[] areaArgs = { typeof(int), typeof(Orientation), typeof(ObjectLayer), typeof(GameObject) };
            MethodBase markArea = AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.MarkArea), areaArgs);
            MethodBase unmarkArea = AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.UnmarkArea), areaArgs);
            // Layer ownership first: if any of these fails, the feature is broken and no crossing can be made.
            Prefix(markArea, nameof(MarkArea_Prefix), "BuildingDef.MarkArea");
            Postfix(markArea, nameof(LayerChanged_Postfix), "BuildingDef.MarkArea");
            Prefix(unmarkArea, nameof(UnmarkArea_Prefix), "BuildingDef.UnmarkArea");
            Postfix(unmarkArea, nameof(LayerChanged_Postfix), "BuildingDef.UnmarkArea");

            MethodBase isAreaClear = AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.IsAreaClear), new[]
            {
                typeof(GameObject), typeof(int), typeof(Orientation), typeof(ObjectLayer), typeof(ObjectLayer),
                typeof(bool), typeof(bool), typeof(string).MakeByRefType(), typeof(bool),
            });
            Postfix(isAreaClear, nameof(IsAreaClear_Postfix), "BuildingDef.IsAreaClear");
            Prefix(isAreaClear, nameof(IsAreaClear_Prefix), "BuildingDef.IsAreaClear");
            Finalizer(isAreaClear, nameof(Restore_Finalizer), "BuildingDef.IsAreaClear");

            MethodBase isValidBuild = AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.IsValidBuildLocation), new[]
            {
                typeof(GameObject), typeof(int), typeof(Orientation), typeof(bool), typeof(string).MakeByRefType(),
            });
            Prefix(isValidBuild, nameof(IsValidBuildLocation_Prefix), "BuildingDef.IsValidBuildLocation");
            Finalizer(isValidBuild, nameof(Restore_Finalizer), "BuildingDef.IsValidBuildLocation");

            Postfix(AccessTools.Method(typeof(BaseUtilityBuildTool), nameof(BaseUtilityBuildTool.CheckValidPathPiece)),
                nameof(CheckValidPathPiece_Postfix), "BaseUtilityBuildTool.CheckValidPathPiece");
        }

        private static bool IsTubeDef(BuildingDef def)
        {
            if (def == null)
            {
                return false;
            }
            if (tubeDef == null && def.PrefabID == TravelTubeConfig.ID)
            {
                tubeDef = def;
            }
            return ReferenceEquals(def, tubeDef);
        }

        private static bool IsLadderDef(BuildingDef def)
        {
            if (def == null)
            {
                return false;
            }
            if (!ladderDefs.TryGetValue(def, out bool ladder))
            {
                ladder = def.TileLayer == ObjectLayer.LadderTile && def.WidthInCells == 1 && def.HeightInCells == 1
                    && def.BuildingComplete != null && def.BuildingComplete.GetComponent<Ladder>() != null;
                ladderDefs[def] = ladder;
            }
            return ladder;
        }

        /// <summary>Def of a finished building or a construction site.</summary>
        private static BuildingDef DefOf(GameObject go)
        {
            if (go == null)
            {
                return null;
            }
            Building building = go.GetComponent<Building>();
            return building != null ? building.Def : null;
        }

        private static bool IsCrossing(int cell)
        {
            if (!Grid.ObjectLayers[TubeLayer].TryGetValue(cell, out GameObject tube) || tube == null)
            {
                return false;
            }
            if (!Grid.ObjectLayers[BuildingLayer].TryGetValue(cell, out GameObject top) || top == null || top == tube)
            {
                return false;
            }
            return IsLadderDef(DefOf(top)) && IsTubeDef(DefOf(tube));
        }

        // A tube (finished or planned) under a ladder leaves the building layer to the ladder.
        private static bool MarkArea_Prefix(BuildingDef __instance, int cell, ObjectLayer layer, GameObject go)
        {
            try
            {
                if (layer == ObjectLayer.Building && IsTubeDef(__instance) && Grid.IsValidCell(cell))
                {
                    GameObject top = Grid.Objects[cell, BuildingLayer];
                    if (top != null && top != go && IsLadderDef(DefOf(top)))
                    {
                        return false;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.MarkArea", e);
            }
            return true;
        }

        // When the part holding the building layer leaves a crossing, the other part takes it over directly,
        // without a null in between (a null tells a Duplicant waiting in a tube there that the tube is gone).
        private static bool UnmarkArea_Prefix(BuildingDef __instance, int cell, ObjectLayer layer, GameObject go)
        {
            try
            {
                if (layer != ObjectLayer.Building || !Grid.IsValidCell(cell))
                {
                    return true;
                }
                bool tube = IsTubeDef(__instance);
                if (!tube && !IsLadderDef(__instance))
                {
                    return true;
                }
                GameObject top = Grid.Objects[cell, BuildingLayer];
                if (top == go)
                {
                    GameObject partner = Grid.Objects[cell, tube ? LadderLayer : TubeLayer];
                    if (partner != null && partner != go && (tube ? IsLadderDef(DefOf(partner)) : IsTubeDef(DefOf(partner))))
                    {
                        // Neither part has ports or links, so the rest of UnmarkArea has nothing to do.
                        Grid.Objects[cell, BuildingLayer] = partner;
                        return false;
                    }
                }
                else if (tube && top != null && IsLadderDef(DefOf(top)))
                {
                    // This tube never held the building layer, so nothing announces that it left: do it, so a
                    // Duplicant waiting in it drops out as it would from any removed tube.
                    GameScenePartitioner.Instance.TriggerEvent(cell, GameScenePartitioner.Instance.objectLayers[BuildingLayer], null);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.UnmarkArea", e);
            }
            return true;
        }

        private static void LayerChanged_Postfix(BuildingDef __instance, int cell, ObjectLayer layer)
        {
            try
            {
                if ((layer == ObjectLayer.Building || layer == ObjectLayer.TravelTubeTile) && Grid.IsValidCell(cell)
                    && (IsTubeDef(__instance) || IsLadderDef(__instance)))
                {
                    UpdateTubeDepth(cell);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.UpdateTubeDepth", e);
            }
        }

        /// <summary>Draws a finished tube behind the ladder in a crossing, and at its usual depth otherwise.</summary>
        private static void UpdateTubeDepth(int cell)
        {
            if (!Grid.ObjectLayers[TubeLayer].TryGetValue(cell, out GameObject tube) || tube == null)
            {
                return;
            }
            BuildingComplete complete = tube.GetComponent<BuildingComplete>();
            if (complete == null || !IsTubeDef(complete.Def))
            {
                return;
            }
            GameObject top = Grid.Objects[cell, BuildingLayer];
            bool crossing = top != null && top != tube && IsLadderDef(DefOf(top));
            Grid.SceneLayer wanted = crossing ? TubeBehindLadder : complete.Def.SceneLayer;
            // Buildings never set KBatchedAnimController.sceneLayer, so compare the depth itself.
            if (Mathf.Approximately(tube.transform.GetPosition().z, Grid.GetLayerZ(wanted)))
            {
                return;
            }
            KBatchedAnimController anim = tube.GetComponent<KBatchedAnimController>();
            if (anim != null)
            {
                anim.SetSceneLayer(wanted);
            }
        }

        /// <summary>
        /// For a tube or ladder placement check, takes the other kind off the building layer until the
        /// finalizer. Construction sites re-check their own location, so an existing site is let through
        /// with the option off.
        /// </summary>
        private static void Hide(BuildingDef def, GameObject source_go, int cell, bool allowWhenOff)
        {
            if (!ReferenceEquals(hiddenObject, null) || def == null || def.WidthInCells != 1 || def.HeightInCells != 1)
            {
                return;
            }
            bool placingTube = IsTubeDef(def);
            if (!placingTube && !IsLadderDef(def))
            {
                return;
            }
            if (!instance.Active && !(allowWhenOff && source_go != null && source_go.GetComponent<Constructable>() != null))
            {
                return;
            }
            if (!Grid.IsValidCell(cell) || !Grid.ObjectLayers[BuildingLayer].TryGetValue(cell, out GameObject top)
                || top == null || top == source_go)
            {
                return;
            }
            BuildingDef topDef = DefOf(top);
            if (placingTube ? !IsLadderDef(topDef) : !IsTubeDef(topDef))
            {
                return;
            }
            // A tile already planned over this ladder would bury the tube.
            if (placingTube && Grid.Objects[cell, (int)ObjectLayer.ReplacementTile] != null)
            {
                return;
            }
            Grid.ObjectLayers[BuildingLayer].Remove(cell);
            hiddenCell = cell;
            hiddenObject = top;
        }

        private static void IsAreaClear_Prefix(BuildingDef __instance, GameObject source_go, int cell, ObjectLayer layer)
        {
            try
            {
                if (layer == ObjectLayer.Building)
                {
                    Hide(__instance, source_go, cell, false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.IsAreaClear", e);
            }
        }

        private static void IsValidBuildLocation_Prefix(BuildingDef __instance, GameObject source_go, int cell)
        {
            try
            {
                Hide(__instance, source_go, cell, true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.IsValidBuildLocation", e);
            }
        }

        private static void Restore_Finalizer()
        {
            if (ReferenceEquals(hiddenObject, null))
            {
                return;
            }
            try
            {
                Grid.ObjectLayers[BuildingLayer][hiddenCell] = hiddenObject;
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.Restore", e);
            }
            finally
            {
                hiddenObject = null;
                hiddenCell = -1;
            }
        }

        // Nothing but the tube and the ladder may go into a crossing (a tile would replace the ladder and
        // bury the tube). Runs with the option off too, to protect existing crossings.
        private static void IsAreaClear_Postfix(BuildingDef __instance, int cell, Orientation orientation, ObjectLayer layer,
            ref bool __result, ref string fail_reason)
        {
            try
            {
                if (!__result || layer != ObjectLayer.Building || IsTubeDef(__instance) || IsLadderDef(__instance))
                {
                    return;
                }
                CellOffset[] offsets = __instance.PlacementOffsets;
                for (int i = 0; i < offsets.Length; i++)
                {
                    int c = Grid.OffsetCell(cell, Rotatable.GetRotatedCellOffset(offsets[i], orientation));
                    if (Grid.IsValidCell(c) && IsCrossing(c))
                    {
                        __result = false;
                        fail_reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.IsAreaClear_Postfix", e);
            }
        }

        // The tube drag tool only links path cells it considers valid; a ladder cell is not, so the line
        // would be built in pieces. Existing crossings stay linkable with the option off.
        private static void CheckValidPathPiece_Postfix(BaseUtilityBuildTool __instance, int cell, ref bool __result)
        {
            try
            {
                if (__result || !IsTubeDef(__instance.def) || !Grid.IsValidCell(cell))
                {
                    return;
                }
                if (Grid.Objects[cell, (int)ObjectLayer.FoundationTile] != null || Grid.HasDoor[cell])
                {
                    return;
                }
                GameObject top = Grid.Objects[cell, BuildingLayer];
                if (top == null || !IsLadderDef(DefOf(top)))
                {
                    return;
                }
                GameObject tube = Grid.Objects[cell, TubeLayer];
                if (tube == null ? !instance.Active : tube.GetComponent<KAnimGraphTileVisualizer>() == null)
                {
                    return;
                }
                __result = true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("TubeCrossings.CheckValidPathPiece", e);
            }
        }
    }
}
