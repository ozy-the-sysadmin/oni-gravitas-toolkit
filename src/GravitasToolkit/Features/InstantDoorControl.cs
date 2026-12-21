using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A door's Open / Auto / Locked setting, and with <c>InstantDoorControlBuildings</c> the enable / disable button,
    /// take effect at once instead of making a Toggle errand. The game already has that path for its debug instant-build
    /// mode: <see cref="Door.QueueStateChange"/> and <see cref="Toggleable"/>'s QueueToggle each test
    /// <see cref="DebugHandler.InstantBuildMode"/> before making the errand. A transpiler ORs this feature into that one
    /// test, so every building with the game's Door component (other mods' doors too) and every BuildingEnabledButton
    /// follows; Toggleable's other users (switches, teleporters) keep their errand.
    /// A door errand already waiting is cancelled when the player picks another setting; one left alone stays.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:Door|building:PressureDoor", Tags = FeatureTags.ChangesBalance,
        IdeaBy = "Truinto", IdeaMod = "Customize Buildings (more capacity, less dupes)", Stage = FeatureStage.Beta)]
    internal sealed class InstantDoorControl : Feature
    {
        private static InstantDoorControl instance;

        private static bool buildingsBroken;

        public InstantDoorControl()
        {
            instance = this;
        }

        public override string Id => "InstantDoorControl";

        public override bool IsWanted(Options options) => options.InstantDoorControl;

        protected override void InstallPatches()
        {
            Transpiler(AccessTools.Method(typeof(Door), nameof(Door.QueueStateChange)),
                nameof(QueueStateChange_Transpiler), "Door.QueueStateChange");
            TranspilerPart(AccessTools.Method(typeof(Toggleable), nameof(Toggleable.QueueToggle)),
                nameof(QueueToggle_Transpiler), "Toggleable.QueueToggle", ref buildingsBroken);
        }

        private static IEnumerable<CodeInstruction> QueueStateChange_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return AfterInstantBuildMode(instructions, "Door.QueueStateChange",
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(InstantDoorControl), nameof(DoorInstant))));
        }

        private static IEnumerable<CodeInstruction> QueueToggle_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return AfterInstantBuildMode(instructions, "Toggleable.QueueToggle",
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(InstantDoorControl), nameof(ToggleInstant))));
        }

        /// <summary>The method's instructions with <paramref name="inserted"/> right after its one read of InstantBuildMode.</summary>
        private static IEnumerable<CodeInstruction> AfterInstantBuildMode(IEnumerable<CodeInstruction> instructions, string method,
            params CodeInstruction[] inserted)
        {
            FieldInfo instantBuild = AccessTools.Field(typeof(DebugHandler), nameof(DebugHandler.InstantBuildMode));
            var result = new List<CodeInstruction>();
            int found = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                result.Add(instruction);
                if (instruction.LoadsField(instantBuild))
                {
                    result.AddRange(inserted);
                    found++;
                }
            }
            if (found != 1)
            {
                throw new InvalidOperationException(method + " changed shape: " + found + " reads of InstantBuildMode");
            }
            return result;
        }

        /// <summary>The door applies the requested setting at once.</summary>
        private static bool DoorInstant(bool instantBuild, Door door)
        {
            if (instantBuild)
            {
                return true;
            }
            try
            {
                if (!instance.Active)
                {
                    return false;
                }
                // An errand queued before the feature was on would otherwise stay, with its status line, after the change.
                if (door.changeStateChore != null)
                {
                    door.changeStateChore.Cancel("Change state");
                    door.changeStateChore = null;
                    door.GetComponent<KSelectable>().RemoveStatusItem(Db.Get().BuildingStatusItems.ChangeDoorControlState);
                }
                return true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantDoorControl.Door", e);
                return false;
            }
        }

        /// <summary>The toggle applies at once when it is a building's enable / disable button.</summary>
        private static bool ToggleInstant(bool instantBuild, Toggleable toggleable, int targetIdx)
        {
            if (instantBuild)
            {
                return true;
            }
            try
            {
                return instance.Active && Options.Instance != null && Options.Instance.InstantDoorControlBuildings
                    && toggleable.targets[targetIdx].Key is BuildingEnabledButton;
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantDoorControl.Toggle", e);
                return false;
            }
        }
    }
}
