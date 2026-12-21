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
    /// Some buildings place things with offsets that do not go through Rotatable. The common ones are mirrored when a
    /// mirrored building spawns (Rotatable_OnSpawn_Postfix): generator exhaust (EnergyGenerator), Fertilizer Synthesizer-style
    /// emitters (BuildingElementEmitter), dirt from the Compost (ElementDropper), Ethanol Distiller waste
    /// (AlgaeDistillery), fabricator products (ComplexFabricator) and the critter's spot at ranching stations
    /// (RanchStation.Def.GetTargetRanchCell, wrapped when the def is registered). Buildings whose offsets are built into their code are
    /// not offered a mirror (excludedIds: secondary pipe ports read raw, sky checks, fixed drop or spawn cells, fixed
    /// Duplicant spots, a pedestal whose item placement breaks).
    ///
    /// The defs are changed once the option has ever been on (Options.RotateBuildingsUsed), off or not, so a building
    /// mirrored while the option was on keeps its orientation in a save loaded with the option off; at Neutral a
    /// Rotatable changes nothing. A player who never turned it on gets no Rotatable on these buildings, so turning it on
    /// needs a restart (the defs are read once, when the prefabs are made). Only the build tool follows the
    /// option: off, it offers no rotation for the defs changed here and places them unturned. Removing the mod loads
    /// mirrored buildings unturned, which moves the ports and, for an even width, the footprint by one cell.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:Polymerizer|building:OilRefinery", IdeaBy = "Xengulai", IdeaMod = "Rotate Buildings", Stage = FeatureStage.Beta)]
    internal sealed class RotateBuildings : Feature
    {
        private static RotateBuildings instance;

        /// <summary>Prefab ids of the defs this feature made rotatable.</summary>
        private static readonly HashSet<string> changed = new HashSet<string>();

        private static readonly HashSet<string> excludedIds = new HashSet<string>
        {
            // The Printing Pods: nothing to gain, much that assumes their usual shape (ladders: any def with a Ladder).
            "Headquarters", "HijackedHeadquarters", "ExobaseHeadquarters",
            // Secondary pipe ports used unrotated by their dispensers and consumers.
            "RailGun", "RailGunPayloadOpener", "WarpConduitSender", "WarpConduitReceiver",
            // Sky, depth or range checks on fixed columns.
            "ClusterTelescopeEnclosed", "Telescope", "LiquidPumpingStation",
            // Output, spawn or drop cells fixed in code, outside the mirrored footprint.
            "LiquidCooledFan", "IceCooledFan", "SweepBotStation", "NuclearReactor", "CreatureGroundTrap", "CreatureTrap",
            // Duplicant or seat spots fixed on one side.
            "SpaceHeater", "WaterCooler", "ArcadeMachine", "MultiMinionDiningTable",
            // Status checks of a fixed pipe cell ("pipe may melt").
            "GlassForge", "UraniumCentrifuge",
            // Item placement breaks when turned; oxygen always above when turned.
            "ItemPedestal", "DevLifeSupport",
        };

        public RotateBuildings()
        {
            instance = this;
        }

        public override string Id => "RotateBuildings";

        public override string[] ConflictingMods => new[] { "2555723006.Steam", "1715709940.Steam" };

        public override bool IsWanted(Options options) => options.RotateBuildings;

        /// <summary>Off at load: the defs still change if the option was ever on, so mirrored buildings keep their side.</summary>
        protected override void KeepWhileOff()
        {
            if (!Options.Instance.RotateBuildingsUsed && OptionsPredateUsedFlag())
            {
                // Options written before the flag existed: the option may have been on then, and mirrored buildings exist.
                MarkUsed();
            }
            if (Options.Instance.RotateBuildingsUsed)
            {
                InstallPatches();
            }
        }

        private static bool OptionsPredateUsedFlag()
        {
            try
            {
                string path = PeterHan.PLib.Options.POptions.GetConfigFilePath(typeof(Options));
                return System.IO.File.Exists(path) && !System.IO.File.ReadAllText(path).Contains("\"" + nameof(Options.RotateBuildingsUsed) + "\"");
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.UsedFlag", e);
                return true;
            }
        }

        private static void MarkUsed()
        {
            Options.Instance.RotateBuildingsUsed = true;
            PeterHan.PLib.Options.POptions.WriteSettings(Options.Instance);
        }

        protected override void InstallPatches()
        {
            if (Wanted && !Options.Instance.RotateBuildingsUsed)
            {
                MarkUsed();
            }
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.CanRotate)),
                nameof(CanRotate_Prefix), "BuildTool.CanRotate");
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.GetPermittedRotations)),
                nameof(GetPermittedRotations_Prefix), "BuildTool.GetPermittedRotations");
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.TryRotate)),
                nameof(TryRotate_Prefix), "BuildTool.TryRotate");
            Prefix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.SetToolOrientation)),
                nameof(SetToolOrientation_Prefix), "BuildTool.SetToolOrientation");
            Postfix(AccessTools.Method(typeof(Rotatable), nameof(Rotatable.OnSpawn)), nameof(Rotatable_OnSpawn_Postfix), "Rotatable.OnSpawn");
            Prefix(AccessTools.Method(typeof(Assets), nameof(Assets.AddBuildingDef)), nameof(AddBuildingDef_Prefix), "Assets.AddBuildingDef");
            // Last: if a patch above failed, the feature is broken and this one is skipped, so no def
            // becomes rotatable without a way to hold it back.
            Prefix(AccessTools.Method(typeof(BuildingLoader), nameof(BuildingLoader.CreateBuildingComplete)),
                nameof(CreateBuildingComplete_Prefix), "BuildingLoader.CreateBuildingComplete");
        }

        /// <summary>The rotation this feature gives the def, or null to leave it as it is.</summary>
        private static PermittedRotations? Choose(GameObject template, BuildingDef def)
        {
            if (def.PermittedRotations != PermittedRotations.Unrotatable || def.IsFoundation || def.isUtility || def.isKAnimTile
                || def.ObjectLayer != ObjectLayer.Building || def.AttachmentSlotTag.IsValid || excludedIds.Contains(def.PrefabID)
                || template.GetDef<ChainedBuilding.Def>() != null || template.GetComponent<Ladder>() != null)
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

        // The ranching def is added in DoPostConfigureComplete, after the prefabs are made; the finished def is registered here.
        private static void AddBuildingDef_Prefix(BuildingDef def)
        {
            try
            {
                RanchStation.Def ranch = def != null && def.BuildingComplete != null && changed.Contains(def.PrefabID)
                    ? def.BuildingComplete.GetDef<RanchStation.Def>() : null;
                if (ranch != null && ranch.GetTargetRanchCell != null)
                {
                    Func<RanchStation.Instance, int> target = ranch.GetTargetRanchCell;
                    ranch.GetTargetRanchCell = smi => MirroredRanchCell(smi, target(smi));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.CreateBuildingComplete.Ranch", e);
            }
        }

        private static int MirroredRanchCell(RanchStation.Instance smi, int cell)
        {
            try
            {
                if (Grid.IsValidCell(cell) && !smi.IsNullOrStopped()
                    && smi.gameObject.TryGetComponent(out Rotatable rotatable) && rotatable.GetOrientation() == Orientation.FlipH)
                {
                    int origin = Grid.PosToCell(smi.transform.GetPosition());
                    return Grid.XYToCell(2 * Grid.CellColumn(origin) - Grid.CellColumn(cell), Grid.CellRow(cell));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.RanchCell", e);
            }
            return cell;
        }

        /// <summary>A mirrored building spawned (built or loaded): mirror the offsets its parts use without Rotatable.</summary>
        private static void Rotatable_OnSpawn_Postfix(Rotatable __instance)
        {
            try
            {
                if (__instance.GetOrientation() != Orientation.FlipH || !__instance.TryGetComponent(out Building building)
                    || !changed.Contains(building.Def.PrefabID))
                {
                    return;
                }
                if (__instance.TryGetComponent(out EnergyGenerator generator) && generator.formula.outputs != null)
                {
                    EnergyGenerator.OutputItem[] outputs = (EnergyGenerator.OutputItem[])generator.formula.outputs.Clone();
                    for (int i = 0; i < outputs.Length; i++)
                    {
                        outputs[i].emitOffset = new CellOffset(-outputs[i].emitOffset.x, outputs[i].emitOffset.y);
                    }
                    generator.formula.outputs = outputs;
                }
                if (__instance.TryGetComponent(out BuildingElementEmitter emitter))
                {
                    emitter.modifierOffset.x = -emitter.modifierOffset.x;
                }
                if (__instance.TryGetComponent(out ElementDropper dropper))
                {
                    dropper.emitOffset.x = -dropper.emitOffset.x;
                }
                if (__instance.TryGetComponent(out AlgaeDistillery distillery))
                {
                    distillery.emitOffset.x = -distillery.emitOffset.x;
                }
                if (__instance.TryGetComponent(out ComplexFabricator fabricator))
                {
                    fabricator.outputOffset.x = -fabricator.outputOffset.x;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RotateBuildings.MirrorOffsets", e);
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
