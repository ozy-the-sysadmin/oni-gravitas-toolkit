using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using STRINGS;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Gives the Incubator an automation output that is green while the Incubator has a use for power,
    /// so the player can switch it off the rest of the time.
    ///
    /// What the Incubator does with power, from the game's code:
    /// - The egg incubates at the same rate powered or not. IncubationMonitor applies its "Incubating"
    ///   effect whenever the egg is not suppressed, and an egg in an Incubator is never suppressed; the
    ///   monitor's incubatorIsActive parameter is set but read by nothing.
    /// - The lullaby ("Lullabied", effect EggSong, +400% incubation for 600 s) is an Effect saved on the
    ///   egg. Its timer runs down in Effects.Sim1000ms whatever the Incubator's state, and nothing removes
    ///   it when power is lost. Cutting power keeps the bonus.
    /// - EggIncubator.UpdateChore creates the EggSing errand only while the Incubator is operational and
    ///   the egg has no EggSong effect, and cancels it when power goes.
    /// - Egg delivery is a FetchChore with the default operational requirement, so an empty Incubator
    ///   needs to be operational to receive its egg. An empty Incubator draws nothing (it is "active"
    ///   only with an occupant), so asking for power then costs nothing.
    /// - With an occupant the Incubator draws its full 240 W whenever it is operational.
    ///
    /// So the signal is green when an egg is waiting for a lullaby, or when the Incubator is empty with
    /// an egg delivery requested, and red otherwise (egg already sung to, hatched baby inside, nothing
    /// requested). The signal never depends on the Incubator's own operational state, so wiring it to the
    /// Incubator's own enable input (the port next to it) or to a Power Shutoff cannot oscillate, and
    /// the lullaby is not lost while the Incubator is off.
    ///
    /// The port is added to the building definition, so the game builds it into the finished, preview
    /// and under-construction prefabs and checks it for overlaps. A save made with the port loads cleanly
    /// without the mod: LogicPorts ignores saved output values when the building has no output port.
    /// The toggle takes effect after a restart.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:EggIncubator", Building = "EggIncubator", IdeaBy = "菜刀轮椅杀人魔", IdeaMod = "Smart Egg Incubator")]
    internal sealed class IncubatorSignal : Feature
    {
        private static LocString PortName = "Lullaby Wanted";
        private static LocString PortActive = "Sends a {0} while the egg inside is due a lullaby, or while the Incubator is empty and waiting for an egg delivery";
        private static LocString PortInactive = "Otherwise, sends a {0}";
        private static LocString GreenSignal = "Green Signal";
        private static LocString RedSignal = "Red Signal";

        public static readonly HashedString PortId = "GravitasToolkit_IncubatorLullaby";

        /// <summary>
        /// Bottom right cell. The Incubator is 2 wide; its power input and automatic enable port sit on
        /// the bottom left cell (0, 0), so a two-cell wire along the floor joins output and enable input.
        /// </summary>
        private static readonly CellOffset PortOffset = new CellOffset(1, 0);

        private static IncubatorSignal instance;

        public IncubatorSignal()
        {
            instance = this;
        }

        public override string Id => "IncubatorSignal";

        public override string[] ConflictingMods => new[] { "2206905516", "2206905516.Steam" };

        public override bool IsWanted(Options options) => options.IncubatorSignal;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(EggIncubatorConfig), nameof(EggIncubatorConfig.CreateBuildingDef)),
                nameof(CreateBuildingDef_Postfix), "EggIncubatorConfig.CreateBuildingDef");
            Postfix(AccessTools.Method(typeof(EggIncubatorConfig), nameof(EggIncubatorConfig.DoPostConfigureComplete)),
                nameof(DoPostConfigureComplete_Postfix), "EggIncubatorConfig.DoPostConfigureComplete");
        }

        private static void CreateBuildingDef_Postfix(BuildingDef __result)
        {
            try
            {
                if (!instance.Active || __result == null)
                {
                    return;
                }
                if (__result.LogicOutputPorts == null)
                {
                    __result.LogicOutputPorts = new List<LogicPorts.Port>();
                }
                __result.LogicOutputPorts.Add(LogicPorts.Port.OutputPort(PortId, PortOffset, PortName,
                    string.Format(PortActive, UI.FormatAsAutomationState(GreenSignal, UI.AutomationState.Active)),
                    string.Format(PortInactive, UI.FormatAsAutomationState(RedSignal, UI.AutomationState.Standby))));
            }
            catch (Exception e)
            {
                Log.WarnOnce("IncubatorSignal.CreateBuildingDef", e);
            }
        }

        private static void DoPostConfigureComplete_Postfix(UnityEngine.GameObject go)
        {
            try
            {
                if (instance.Active && go != null)
                {
                    go.AddOrGet<Sender>();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("IncubatorSignal.DoPostConfigureComplete", e);
            }
        }

        /// <summary>Drives the output port of one Incubator. Holds nothing that needs saving.</summary>
        [SkipSaveFileSerialization]
        public sealed class Sender : KMonoBehaviour, ISim1000ms
        {
            private static readonly Action<object, object> OnOccupantChangedDelegate =
                (component, data) => ((Sender)component).Refresh();

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
            [MyCmpGet]
            private EggIncubator incubator;

            [MyCmpGet]
            private LogicPorts ports;
#pragma warning restore CS0649

            protected override void OnSpawn()
            {
                base.OnSpawn();
                Subscribe((int)GameHashes.OccupantChanged, OnOccupantChangedDelegate, this);
                Refresh();
            }

            // The lullaby effect expires, and the errand appears, in the game's own 1 s updates.
            public void Sim1000ms(float dt)
            {
                Refresh();
            }

            private void Refresh()
            {
                try
                {
                    if (incubator == null || ports == null || ports.outputPortInfo == null)
                    {
                        return;
                    }
                    int value = Wanted() ? 1 : 0;
                    // Sending fires LogicEvent on the building even when the value is unchanged; send changes only.
                    if (ports.outputPorts == null || ports.GetOutputValue(PortId) != value)
                    {
                        ports.SendSignal(PortId, value);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("IncubatorSignal.Refresh", e);
                }
            }

            /// <summary>Same test as the game's EggIncubator.EggNeedsAttention, plus a pending egg delivery.</summary>
            private bool Wanted()
            {
                UnityEngine.GameObject occupant = incubator.Occupant;
                if (occupant == null)
                {
                    return incubator.GetActiveRequest != null;
                }
                IncubationMonitor.Instance monitor = occupant.GetSMI<IncubationMonitor.Instance>();
                return monitor != null && !monitor.HasSongBuff();
            }
        }
    }
}
