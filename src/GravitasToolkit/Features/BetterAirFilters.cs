using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the Deodorizer (internal id AirFilter) be rotated and built against a wall or ceiling as
    /// well as on a floor.
    ///
    /// It uses the game's own mechanism for buildings that mount on any side (Duplicant Motion
    /// Sensor, Robo-Miner): BuildLocationRule.OnFoundationRotatable checks the "floor" cell after
    /// rotating it by the building's orientation, so Neutral needs a floor, R90 a wall on the left,
    /// R180 a ceiling and R270 a wall on the right. PermittedRotations.R360 makes BuildingLoader add a
    /// Rotatable to the prefabs, which turns the art, the collider and every offset with it. All the
    /// Deodorizer's offsets (power port, gas intake, oxygen and clay output) are at its own cell, so
    /// rotation changes nothing about how it works.
    ///
    /// The def is changed only when the option is on at start (turning it on needs a restart; off at
    /// start, nothing is patched and the Deodorizer is the base game's). Turned off in game, the def
    /// stays rotatable until the restart, because RequiresFoundation re-checks the foundation on every
    /// spawn with the def's rule and the saved orientation: a def that went back to OnFloor would leave
    /// every mounted Deodorizer "Missing foundation". Meanwhile only the build tool is held to vanilla
    /// behaviour (no rotation, so only floor placements). With Neutral orientation OnFoundationRotatable
    /// checks exactly what OnFloor checks, with the same failure text.
    ///
    /// Starting with the option off, or removing the mod, cannot be made safe for mounted ones: the def
    /// is then OnFloor and the saved orientation is skipped, so a Deodorizer on a wall or ceiling loads
    /// upright, shows "Missing foundation" and stops until it is rebuilt on a floor.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:AirFilter", Building = "AirFilter", IdeaBy = "Jarodamus Prime", IdeaMod = "Better Air Filters")]
    internal sealed class BetterAirFilters : Feature
    {
        private static BetterAirFilters instance;

        public BetterAirFilters()
        {
            instance = this;
        }

        public override string Id => "BetterAirFilters";

        public override string[] ConflictingMods => new[] { "better_air_filters", "BetterAirFilterv2" };

        public override bool IsWanted(Options options) => options.BetterAirFilters;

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
            // Last: if a build tool patch above failed, the feature is broken and this one is skipped,
            // so the Deodorizer stays fully vanilla rather than rotatable with no way to hold it back.
            Postfix(AccessTools.Method(typeof(AirFilterConfig), nameof(AirFilterConfig.CreateBuildingDef)),
                nameof(CreateBuildingDef_Postfix), "AirFilterConfig.CreateBuildingDef");
        }

        private static void CreateBuildingDef_Postfix(BuildingDef __result)
        {
            try
            {
                if (__result != null)
                {
                    __result.BuildLocationRule = BuildLocationRule.OnFoundationRotatable;
                    __result.PermittedRotations = PermittedRotations.R360;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BetterAirFilters.CreateBuildingDef", e);
            }
        }

        /// <summary>True while the option is off and the build tool holds a Deodorizer: rotation is then withheld.</summary>
        private static bool HoldBack(BuildTool tool)
        {
            return !instance.Active && tool != null && tool.def != null && tool.def.PrefabID == AirFilterConfig.ID;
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
                Log.WarnOnce("BetterAirFilters.CanRotate", e);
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
                Log.WarnOnce("BetterAirFilters.GetPermittedRotations", e);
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
                Log.WarnOnce("BetterAirFilters.TryRotate", e);
                return true;
            }
        }

        // "Copy building" passes the copied Deodorizer's orientation; with the option off, place it upright.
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
                Log.WarnOnce("BetterAirFilters.SetToolOrientation", e);
            }
        }
    }
}
