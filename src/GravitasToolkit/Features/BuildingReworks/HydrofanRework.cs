using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using KSerialization;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// Hydrofan, which the game no longer offers, as a piped radiator with a thermostat: heat moves between the liquid
    /// flowing through it and the gas around it, and none is made or lost. The liquid goes straight from pipe to pipe, so
    /// the building holds nothing. With the switch off the building is hidden again and existing ones are the base game's
    /// hand-operated Hydrofan; the thermostat setting stays in the save.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:LiquidCooledFan", Building = "LiquidCooledFan", Tags = FeatureTags.AddsBuildings | FeatureTags.ChangesBalance | FeatureTags.SavedWithColony, Stage = FeatureStage.Alpha)]
    internal sealed class HydrofanRework : BuildingRework
    {
        private const float Watts = 60f;

        /// <summary>The cells around the 2x2 body it exchanges heat with, both corners included.</summary>
        internal static readonly Vector2I RangeMin = new Vector2I(-1, 0);
        internal static readonly Vector2I RangeMax = new Vector2I(2, 3);

        private static HydrofanRework instance;

        public HydrofanRework()
        {
            instance = this;
        }

        public override string Id => "BuildingReworksHydrofan";

        public override string PrefabId => LiquidCooledFanConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksHydrofan;

        internal static bool IsOn => instance.Active;

        protected override void InstallPatches()
        {
            base.InstallPatches();
            Prefix(AccessTools.Method(typeof(LiquidCooledFanConfig), nameof(LiquidCooledFanConfig.ConfigureBuildingTemplate)),
                nameof(ConfigureBuildingTemplate_Prefix), "LiquidCooledFanConfig.ConfigureBuildingTemplate");
            Postfix(AccessTools.Method(typeof(LiquidCooledFanConfig), nameof(LiquidCooledFanConfig.CreateBuildingDef)),
                nameof(CreateBuildingDef_Postfix), "LiquidCooledFanConfig.CreateBuildingDef");
        }

        // The game reads Deprecated, the ports and the power need while it registers the def, before Configure.
        private static void CreateBuildingDef_Postfix(BuildingDef __result)
        {
            if (!IsOn)
            {
                return;
            }
            try
            {
                __result.Deprecated = false;
                __result.InputConduitType = ConduitType.Liquid;
                __result.OutputConduitType = ConduitType.Liquid;
                __result.UtilityInputOffset = new CellOffset(0, 0);
                __result.UtilityOutputOffset = new CellOffset(1, 1);
                __result.RequiresPowerInput = true;
                __result.PowerInputOffset = new CellOffset(1, 0);
                __result.EnergyConsumptionWhenActive = Watts;
                string key = "STRINGS.BUILDINGS.PREFABS." + __result.PrefabID.ToUpperInvariant();
                Strings.Add(key + ".DESC", ReworkText.HydrofanDesc);
                Strings.Add(key + ".EFFECT", ReworkText.HydrofanEffect);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildingReworks.Hydrofan.Def", e);
            }
        }

        // Replaces the operator, the hand delivery and the gas intake. The two storages stay, in the base game's order, so
        // what an old Hydrofan holds is loaded and can be put out.
        private static bool ConfigureBuildingTemplate_Prefix(GameObject go)
        {
            if (!IsOn)
            {
                return true;
            }
            try
            {
                go.AddComponent<Storage>();
                go.AddComponent<Storage>();
                go.AddOrGet<LoopingSounds>();
                go.AddOrGet<CopyBuildingSettings>();
                go.AddOrGet<Radiator>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildingReworks.Hydrofan.Template", e);
            }
            return false;
        }

        public override void Configure(BuildingDef def)
        {
            // The game gives every building with a liquid input a consumer. It stays, as the input requirement reads the
            // connection from it, but takes nothing: Radiator moves the liquid.
            def.BuildingComplete.GetComponent<ConduitConsumer>().isOn = false;
            def.BuildingComplete.GetComponent<RequireInputs>().requireConduitHasMass = false;
            def.BuildingComplete.GetComponent<RequireOutputs>().ignoreFullPipe = true;
        }

        public override void KeepSavedData(BuildingDef def)
        {
            PrefabComponents.KeepIfSaved<Radiator>(def.BuildingComplete);
        }

        /// <summary>The heat exchange of one Hydrofan. Inert, with its setting kept, while the switch is off.</summary>
        [SerializationConfig(MemberSerialization.OptIn)]
        public sealed class Radiator : KMonoBehaviour, ISingleSliderControl, IGameObjectEffectDescriptor
        {
            private static float KilowattsPerDegree => 0.5f * ExchangeShare;
            private static float MaxKilowatts => 10f * ExchangeShare;
            private static float ExchangeShare => Options.Instance.BuildingReworksHydrofanExchange / 100f;
            private const float MinCellMass = 0.25f;

            /// <summary>How close to freezing or boiling the liquid may be brought.</summary>
            private const float PipeMargin = 3f;

            private const float MinSetting = 273.15f;
            private const float MaxSetting = 313.15f;

            /// <summary>Below this it counts as idle, kDTU/s.</summary>
            private const float IdleKilowatts = 0.05f;

            /// <summary>Pipe ticks without exchange before it stops: liquid often arrives in bursts.</summary>
            private const int IdleTicks = 3;

            /// <summary>Shared by all: filled and read within one call, on the main thread.</summary>
            private static readonly List<int> cells = new List<int>(16);

            private static StatusItem workingStatus;
            private static StatusItem idleStatus;

            [Serialize]
            private float targetTemperature = 295.15f;

#pragma warning disable CS0649 // Set by the game's component injection.
            [MyCmpReq]
            private Operational operational;

            [MyCmpReq]
            private Building building;

            [MyCmpReq]
            private KSelectable selectable;

            [MyCmpGet]
            private KBatchedAnimController animController;
#pragma warning restore CS0649

            private int inputCell = Grid.InvalidCell;
            private int outputCell = Grid.InvalidCell;
            private Action<float> onConduitUpdate;
            private int idleTicks;

            /// <summary>Heat given to the liquid in the last pipe tick, kDTU/s: above 0 it cools the room, below 0 it heats it.</summary>
            public float Kilowatts { get; private set; }

            protected override void OnSpawn()
            {
                base.OnSpawn();
                if (!IsOn)
                {
                    return;
                }
                foreach (Storage storage in GetComponents<Storage>())
                {
                    storage.DropAll(vent_gas: true);
                }
                inputCell = building.GetUtilityInputCell();
                outputCell = building.GetUtilityOutputCell();
                onConduitUpdate = OnConduitUpdate;
                Game.Instance.liquidConduitFlow.AddConduitUpdater(onConduitUpdate);
                Subscribe((int)GameHashes.CopySettings, OnCopySettings);
                Subscribe((int)GameHashes.ActiveChanged, OnActiveChanged);
                Subscribe((int)GameHashes.OperationalChanged, OnOperationalChanged);
                UpdateStatus();
            }

            protected override void OnCleanUp()
            {
                if (onConduitUpdate != null && Game.Instance != null)
                {
                    Game.Instance.liquidConduitFlow.RemoveConduitUpdater(onConduitUpdate);
                }
                base.OnCleanUp();
            }

            private void OnConduitUpdate(float dt)
            {
                try
                {
                    float heat = 0f;
                    ConduitFlow flow = Game.Instance.liquidConduitFlow;
                    if (flow.HasConduit(inputCell) && flow.HasConduit(outputCell))
                    {
                        heat = PassThrough(flow, dt);
                    }
                    Kilowatts = heat / dt;
                    idleTicks = Mathf.Abs(Kilowatts) >= IdleKilowatts ? 0 : idleTicks + 1;
                    operational.SetActive(operational.IsOperational && idleTicks < IdleTicks);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("BuildingReworks.Hydrofan.Flow", e);
                }
            }

            /// <summary>Moves what fits from the input pipe to the output pipe, exchanging heat on the way. Returns the heat the liquid gained.</summary>
            private float PassThrough(ConduitFlow flow, float dt)
            {
                ConduitFlow.ConduitContents contents = flow.GetContents(inputCell);
                ConduitFlow.ConduitContents beyond = flow.GetContents(outputCell);
                if (contents.mass <= 0f || (beyond.mass > 0f && beyond.element != contents.element))
                {
                    return 0f;
                }
                float mass = Mathf.Min(contents.mass, flow.MaxMass - beyond.mass);
                if (mass <= 0f)
                {
                    return 0f;
                }
                Element element = ElementLoader.FindElementByHash(contents.element);
                float heat = IsOn && operational.IsOperational ? Exchange(element, mass, contents.temperature, dt) : 0f;
                float temperature = contents.temperature + heat / (mass * element.specificHeatCapacity);
                int germs = (int)(contents.diseaseCount * (mass / contents.mass));
                flow.AddElement(outputCell, contents.element, mass, temperature, contents.diseaseIdx, germs);
                flow.RemoveElement(inputCell, mass);
                return heat;
            }

            /// <summary>
            /// Takes heat from the gas (or gives it) and returns what the liquid gains. Limited by the rate, by the set
            /// temperature, by the point where gas and liquid are equally warm, and by the liquid's freezing and boiling points.
            /// </summary>
            private float Exchange(Element liquid, float mass, float liquidTemperature, float dt)
            {
                Grid.CellToXY(Grid.PosToCell(this), out int x, out int y);
                cells.Clear();
                GameUtil.GetNonSolidCells(x, y, cells, x + RangeMin.x, y + RangeMin.y, x + RangeMax.x, y + RangeMax.y);

                float gasCapacity = 0f, gasHeat = 0f;
                foreach (int cell in cells)
                {
                    if (IsGas(cell))
                    {
                        float capacity = Capacity(cell);
                        gasCapacity += capacity;
                        gasHeat += capacity * Grid.Temperature[cell];
                    }
                }
                if (gasCapacity <= 0f)
                {
                    return 0f;
                }
                float gasTemperature = gasHeat / gasCapacity;
                float gap = gasTemperature - liquidTemperature;
                bool cool = gap > 0f && gasTemperature > targetTemperature;
                bool heat = gap < 0f && gasTemperature < targetTemperature;
                if (!cool && !heat)
                {
                    return 0f;
                }
                // Each cell gives in proportion to what it has beyond the limit, so none passes it.
                float limit = cool ? Mathf.Max(targetTemperature, liquidTemperature) : Mathf.Min(targetTemperature, liquidTemperature);
                float sign = cool ? 1f : -1f;
                float available = 0f;
                foreach (int cell in cells)
                {
                    available += Available(cell, limit, sign);
                }
                float liquidCapacity = mass * liquid.specificHeatCapacity;
                float liquidRoom = cool ? liquid.highTemp - PipeMargin - liquidTemperature : liquidTemperature - liquid.lowTemp - PipeMargin;
                float amount = Mathf.Min(KilowattsPerDegree * Mathf.Abs(gap), MaxKilowatts) * dt;
                amount = Mathf.Min(amount, available);
                amount = Mathf.Min(amount, liquidCapacity * liquidRoom);
                amount = Mathf.Min(amount, Mathf.Abs(gap) * gasCapacity * liquidCapacity / (gasCapacity + liquidCapacity));
                if (amount <= 0f)
                {
                    return 0f;
                }
                foreach (int cell in cells)
                {
                    float share = Available(cell, limit, sign);
                    if (share > 0f)
                    {
                        SimMessages.ModifyEnergy(cell, -sign * amount * share / available, 10000f, SimMessages.EnergySourceID.StructureTemperature);
                    }
                }
                return sign * amount;
            }

            private static bool IsGas(int cell) => Grid.Element[cell].IsGas && Grid.Mass[cell] >= MinCellMass;

            private static float Capacity(int cell) => Grid.Mass[cell] * Grid.Element[cell].specificHeatCapacity;

            private static float Available(int cell, float limit, float sign) =>
                IsGas(cell) ? Mathf.Max(0f, sign * (Grid.Temperature[cell] - limit)) * Capacity(cell) : 0f;

            private void OnCopySettings(object data)
            {
                if (data is GameObject source && source.TryGetComponent(out Radiator other))
                {
                    targetTemperature = other.targetTemperature;
                }
            }

            private void OnActiveChanged(object _)
            {
                if (animController != null)
                {
                    animController.Play(operational.IsActive ? "working_loop" : "off", operational.IsActive ? KAnim.PlayMode.Loop : KAnim.PlayMode.Once);
                }
                UpdateStatus();
            }

            private void OnOperationalChanged(object _) => UpdateStatus();

            private void UpdateStatus()
            {
                StatusItem status = operational.IsActive ? WorkingStatus : operational.IsOperational ? IdleStatus : null;
                selectable.SetStatusItem(Db.Get().StatusItemCategories.Main, status, this);
            }

            private static StatusItem WorkingStatus
            {
                get
                {
                    if (workingStatus == null)
                    {
                        workingStatus = NewStatus("GravitasToolkit_HydrofanWorking", ReworkText.HydrofanCooling, ReworkText.HydrofanWorkingTooltip);
                        workingStatus.resolveStringCallback = (_, data) =>
                        {
                            float kilowatts = ((Radiator)data).Kilowatts;
                            return string.Format(kilowatts < 0f ? ReworkText.HydrofanHeating : ReworkText.HydrofanCooling,
                                ReworkText.HeatRate(Mathf.Abs(kilowatts)));
                        };
                        workingStatus.resolveTooltipCallback = Tooltip;
                    }
                    return workingStatus;
                }
            }

            private static StatusItem IdleStatus
            {
                get
                {
                    if (idleStatus == null)
                    {
                        idleStatus = NewStatus("GravitasToolkit_HydrofanIdle", ReworkText.HydrofanIdle, ReworkText.HydrofanIdleTooltip);
                        idleStatus.resolveTooltipCallback = Tooltip;
                    }
                    return idleStatus;
                }
            }

            private static string Tooltip(string text, object data) =>
                string.Format(text, GameUtil.GetFormattedTemperature(((Radiator)data).targetTemperature));

            private static StatusItem NewStatus(string id, string name, string tooltip) =>
                new StatusItem(id, name, tooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);

            // ---- ISingleSliderControl, in the player's temperature unit ----

            public string SliderTitleKey => Translations.Root + ".BUILDING_REWORKS.HYDROFAN_SLIDER_TITLE";

            public string SliderUnits => GameUtil.GetTemperatureUnitSuffix();

            public int SliderDecimalPlaces(int index) => 0;

            public float GetSliderMin(int index) => IsOn ? GameUtil.GetConvertedTemperature(MinSetting, roundOutput: true) : 0f;

            // Equal bounds hide the slider (SingleSliderSideScreen.IsValidForTarget).
            public float GetSliderMax(int index) => IsOn ? GameUtil.GetConvertedTemperature(MaxSetting, roundOutput: true) : 0f;

            public float GetSliderValue(int index) => GameUtil.GetConvertedTemperature(targetTemperature, roundOutput: true);

            public void SetSliderValue(float value, int index)
            {
                // Rounded for display: opening the panel sends the same number back, which must not move the setting.
                if (!Mathf.Approximately(value, GetSliderValue(index)))
                {
                    targetTemperature = Mathf.Clamp(GameUtil.GetTemperatureConvertedToKelvin(value), MinSetting, MaxSetting);
                }
            }

            public string GetSliderTooltipKey(int index) => "";

            public string GetSliderTooltip(int index) => Tooltip(ReworkText.HydrofanSliderTooltip, this);

            // ---- IGameObjectEffectDescriptor ----

            public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
            {
                if (!IsOn)
                {
                    return;
                }
                string rate = GameUtil.GetFormattedHeatEnergyRate(MaxKilowatts * 1000f);
                descriptors.Add(new Descriptor(string.Format(ReworkText.HydrofanExchange, rate), string.Format(ReworkText.HydrofanExchangeTooltip,
                    GameUtil.GetFormattedHeatEnergyRate(KilowattsPerDegree * 1000f), rate)));
            }

            /// <summary>The interface's default bodies cannot be used on this runtime.</summary>
            public List<Descriptor> GetDescriptors(GameObject go)
            {
                var list = new List<Descriptor>();
                CollectDescriptors(go, list);
                return list;
            }
        }
    }
}
