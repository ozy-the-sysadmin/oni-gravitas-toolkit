using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// Ice-E Fan as an ice-cooled Tempshift Plate: the stored ice cools the building's own body, and the game's heat
    /// exchange carries that to the cells around it, at a speed set by the metal it is built from. Cranked by a
    /// Duplicant it also blows its 32 kDTU/s into the air. The ice takes exactly the heat the body and the air lose: just
    /// enough of it melts, the rest keeps its temperature. Nothing of ours is saved: ice and meltwater are in the fan's
    /// own two storages, so with the switch off an existing fan is a base-game fan that may hold more ice than it orders.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:IceCooledFan", Building = "IceCooledFan", Tags = FeatureTags.ChangesBalance, Stage = FeatureStage.Alpha)]
    internal sealed class IceFanRework : BuildingRework
    {
        private static float IceCapacity => Options.Instance.BuildingReworksIceFanIce;

        /// <summary>What the ice takes from the body with nobody at the crank, as a share of the metal's full rate.</summary>
        private static float CoolingShare => Options.Instance.BuildingReworksIceFanCooling / 100f;

        /// <summary>Beside the crank side, on the top row: a pipe there runs clear of the floor.</summary>
        private static readonly CellOffset OutputOffset = new CellOffset(1, 1);

        /// <summary>Corners of the exchange area around the 2x2 body: one cell on each side and above, not the floor.</summary>
        private static readonly CellOffset[] ExchangeCorners = { new CellOffset(-1, 0), new CellOffset(2, 2) };

        private static IceFanRework instance;

        public IceFanRework()
        {
            instance = this;
        }

        public override string Id => "BuildingReworksIceFan";

        public override string PrefabId => IceCooledFanConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksIceFan;

        internal static bool IsOn => instance.Active;

        protected override void InstallPatches()
        {
            base.InstallPatches();
            Postfix(AccessTools.Method(typeof(IceCooledFanConfig), nameof(IceCooledFanConfig.CreateBuildingDef)),
                nameof(CreateBuildingDef_Postfix), "IceCooledFanConfig.CreateBuildingDef");
            Prefix(AccessTools.Method(typeof(IceCooledFan), nameof(IceCooledFan.DoCooling)),
                nameof(DoCooling_Prefix), "IceCooledFan.DoCooling");
            Postfix(AccessTools.Method(typeof(IceCooledFan), nameof(IceCooledFan.HasMaterial)),
                nameof(HasMaterial_Postfix), "IceCooledFan.HasMaterial");
            Prefix(AccessTools.Method(typeof(IceCooledFan), nameof(IceCooledFan.UpdateMeter)),
                nameof(UpdateMeter_Prefix), "IceCooledFan.UpdateMeter");
            Postfix(AccessTools.Method(typeof(IceCooledFan.States), nameof(IceCooledFan.States.InitializeStates)),
                nameof(InitializeStates_Postfix), "IceCooledFan.States.InitializeStates");
        }

        // Here rather than in Configure: the recipe and the research entry are made from the def while it is registered.
        private static void CreateBuildingDef_Postfix(BuildingDef __result)
        {
            if (!IsOn)
            {
                return;
            }
            try
            {
                __result.MaterialCategory = new[] { TUNING.MATERIALS.ALL_METALS[0] + "&" + TUNING.MATERIALS.REFINED_METALS[0] };
                // The body is cooled by IceBody, so the crank's whole output goes into the air.
                __result.ExhaustKilowattsWhenActive += __result.SelfHeatKilowattsWhenActive;
                __result.SelfHeatKilowattsWhenActive = 0f;
                string key = "STRINGS.BUILDINGS.PREFABS." + __result.PrefabID.ToUpperInvariant();
                Strings.Add(key + ".DESC", ReworkText.IceFanDesc);
                Strings.Add(key + ".EFFECT", ReworkText.IceFanEffect);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildingReworks.IceFan.Def", e);
            }
        }

        public override void Configure(BuildingDef def)
        {
            GameObject go = def.BuildingComplete;
            IceCooledFan fan = go.GetComponent<IceCooledFan>();
            fan.targetTemperature = IceBody.FloorTemperature;
            // Where it looks for warm air, to be cranked (the upper corner is exclusive): the area it now cools.
            fan.minCoolingRange = new Vector2I(ExchangeCorners[0].x, ExchangeCorners[0].y);
            fan.maxCoolingRange = new Vector2I(ExchangeCorners[1].x + 1, ExchangeCorners[1].y + 1);
            SetIceCapacity(fan, go.GetComponent<ManualDeliveryKG>());

            var port = new ConduitPortInfo(ConduitType.Liquid, OutputOffset);
            go.AddOrGet<ConduitSecondaryOutput>().portInfo = port;
            def.BuildingPreview.AddOrGet<ConduitSecondaryOutput>().portInfo = port;
            def.BuildingUnderConstruction.AddOrGet<ConduitSecondaryOutput>().portInfo = port;
            go.AddOrGet<IceBody>();
        }

        /// <summary>Ice beyond a lowered capacity stays until it melts.</summary>
        private static void SetIceCapacity(IceCooledFan fan, ManualDeliveryKG delivery)
        {
            float capacity = IceCapacity;
            fan.iceStorage.capacityKg = capacity;
            delivery.capacity = capacity;
            delivery.refillMass = capacity * 2f / 3f;
        }

        // The base game charges the full rate to each stored piece, whatever the air really lost.
        private static bool DoCooling_Prefix(IceCooledFan __instance, float dt)
        {
            if (!IsOn || !__instance.TryGetComponent(out IceBody body))
            {
                return true;
            }
            try
            {
                body.CoolAir(dt);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildingReworks.IceFan.DoCooling", e);
            }
            return false;
        }

        private static void HasMaterial_Postfix(IceCooledFan __instance, ref bool __result)
        {
            if (__result && IsOn && __instance.TryGetComponent(out IceBody body) && body.IsBlocked)
            {
                __result = false;
            }
        }

        // The gauge shows the ice left; the base game's shows its temperature, which no longer changes.
        private static bool UpdateMeter_Prefix(IceCooledFan __instance)
        {
            if (!IsOn)
            {
                return true;
            }
            __instance.meter?.SetPositionPercent(Mathf.Clamp01(__instance.iceStorage.MassStored() / IceCapacity));
            return false;
        }

        // The base game's cooling state pauses deliveries when entered and bottles the meltwater when left. Its enter action
        // also checks that there is work to do, kept here.
        private static void InitializeStates_Postfix(IceCooledFan.States __instance)
        {
            if (!IsOn)
            {
                return;
            }
            try
            {
                IceCooledFan.States.State cooling = __instance.workable.cooling;
                if (cooling.enterActions?.Count != 1 || cooling.exitActions?.Count != 1)
                {
                    Log.Warn("BuildingReworks: the Ice-E Fan's cooling state changed in this game build; deliveries still pause while it is cranked");
                    return;
                }
                cooling.enterActions.Clear();
                cooling.exitActions.Clear();
                cooling.Enter("CheckWorkable", smi =>
                {
                    if (!smi.EnvironmentNeedsCooling() || !smi.master.HasMaterial() || !smi.EnvironmentHighEnoughPressure())
                    {
                        smi.GoTo(__instance.unworkable);
                    }
                });
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildingReworks.IceFan.States", e);
            }
        }

        /// <summary>The ice of one fan: cools the body, pays for the crank's cooling, and sends the meltwater away.</summary>
        [SkipSaveFileSerialization]
        public sealed class IceBody : KMonoBehaviour, ISim200ms, IGameObjectEffectDescriptor
        {
            /// <summary>The body is never cooled below this, and the meltwater leaves at it.</summary>
            public const float FloorTemperature = 276.15f;

            /// <summary>The most the ice takes from the body, by what it is built from, at a <see cref="CoolingShare"/> of 1.</summary>
            private const float OreKilowatts = 16f;
            private const float RefinedKilowatts = 32f;

            /// <summary>Exhaust reaches a cell in full from this mass up (StructureTemperatureComponents.ExhaustHeat).</summary>
            private const float FullExhaustMass = 1.5f;

            private const float SpillMass = 10f;
            private const float MaxMeltwater = 50f;
            private const float Crumb = 0.001f;

            private static StatusItem coolingStatus;

#pragma warning disable CS0649 // Set by the game's component injection.
            [MyCmpReq]
            private IceCooledFan fan;

            [MyCmpReq]
            private Operational operational;

            [MyCmpReq]
            private PrimaryElement primaryElement;

            [MyCmpReq]
            private KSelectable selectable;

            [MyCmpReq]
            private Building building;

            [MyCmpReq]
            private ManualDeliveryKG delivery;
#pragma warning restore CS0649

            private HandleVector<int>.Handle structureTemperature;
            private float heatCapacity;
            private float maxKilowatts;
            private int outputCell = Grid.InvalidCell;
            private FlowUtilityNetwork.NetworkItem networkItem;
            private Action<float> onConduitUpdate;
            private Guid coolingGuid;
            private Guid blockedGuid;

            /// <summary>Heat the ice takes from the body now, smoothed for display, kDTU/s.</summary>
            public float BodyKilowatts { get; private set; }

            /// <summary>The meltwater cannot leave: the pipe on the output is full.</summary>
            public bool IsBlocked => fan.liquidStorage.MassStored() >= MaxMeltwater;

            protected override void OnSpawn()
            {
                base.OnSpawn();
                structureTemperature = GameComps.StructureTemperatures.GetHandle(gameObject);
                SetExchangeArea();
                maxKilowatts = primaryElement.Element.HasTag(GameTags.RefinedMetal) ? RefinedKilowatts : OreKilowatts;
                heatCapacity = building.Def.MassForTemperatureModification * primaryElement.Element.specificHeatCapacity;
                int cell = Grid.OffsetCell(Grid.PosToCell(this), OutputOffset);
                if (!Grid.IsValidCell(cell))
                {
                    return;
                }
                outputCell = cell;
                // The building registers only its def's own ports with the pipe network.
                networkItem = new FlowUtilityNetwork.NetworkItem(ConduitType.Liquid, Endpoint.Source, outputCell, gameObject);
                Game.Instance.liquidConduitSystem.AddToNetworks(outputCell, networkItem, is_endpoint: true);
                onConduitUpdate = OnConduitUpdate;
                Game.Instance.liquidConduitFlow.AddConduitUpdater(onConduitUpdate, ConduitFlowPriority.Dispense);
            }

            protected override void OnCleanUp()
            {
                if (networkItem != null && Game.Instance != null)
                {
                    Game.Instance.liquidConduitFlow.RemoveConduitUpdater(onConduitUpdate);
                    Game.Instance.liquidConduitSystem.RemoveFromNetworks(outputCell, networkItem, is_endpoint: true);
                }
                base.OnCleanUp();
            }

            // After the config's own spawn delegate (KPrefabID spawns first), which sets the base game's area.
            private void SetExchangeArea()
            {
                GameComps.StructureTemperatures.GetData(structureTemperature, out StructureTemperatureHeader header, out StructureTemperaturePayload payload);
                payload.OverrideExtents(new Extents(Grid.PosToCell(this), ExchangeCorners, Extents.BoundsCheckCoords));
                header.dirty = true;
                GameComps.StructureTemperatures.SetData(structureTemperature, header, ref payload);
            }

            public void Sim200ms(float dt)
            {
                try
                {
                    if (IsOn && delivery.capacity != IceCapacity)
                    {
                        SetIceCapacity(fan, delivery);
                        delivery.AbortDelivery("Ice capacity changed");
                    }
                    float share = CoolingShare;
                    float taken = 0f;
                    bool canCool = IsOn && operational.IsOperational && !IsBlocked && fan.iceStorage.MassStored() > 0f;
                    if (canCool)
                    {
                        // Half of what is left above the floor: the temperature read is one sim step old.
                        float wanted = Mathf.Min(maxKilowatts * share * dt, 0.5f * heatCapacity * (primaryElement.Temperature - FloorTemperature));
                        taken = Absorb(wanted);
                    }
                    if (taken > 0f || operational.IsActive)
                    {
                        GameComps.StructureTemperatures.ProduceEnergy(structureTemperature, -taken, ReworkText.IceFanHeatSource, dt);
                    }
                    BodyKilowatts = Mathf.Lerp(BodyKilowatts, taken / dt, 0.1f);
                    coolingGuid = selectable.ToggleStatusItem(CoolingStatus, coolingGuid, canCool && share > 0f, this);
                    blockedGuid = selectable.ToggleStatusItem(Db.Get().BuildingStatusItems.ConduitBlockedMultiples, blockedGuid, IsBlocked);
                    SpillWithoutPipe();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("BuildingReworks.IceFan.Sim", e);
                }
            }

            /// <summary>Charges the ice with what the game's exhaust takes out of the air in this step.</summary>
            public void CoolAir(float dt)
            {
                Extents area = GameComps.StructureTemperatures.GetPayload(structureTemperature).GetExtents();
                float reached = 0f;
                for (int y = area.y; y < area.y + area.height; y++)
                {
                    for (int x = area.x; x < area.x + area.width; x++)
                    {
                        reached += Mathf.Min(Grid.Mass[Grid.XYToCell(x, y)], FullExhaustMass) / FullExhaustMass;
                    }
                }
                Absorb(-building.Def.ExhaustKilowattsWhenActive * dt * reached / (area.width * area.height));
            }

            /// <summary>
            /// Puts heat into the ice by melting just enough of it to water at the floor temperature, one piece after
            /// another. Returns the heat it took, less than asked only when the ice runs out.
            /// </summary>
            private float Absorb(float kilojoules)
            {
                float left = kilojoules;
                List<GameObject> items = fan.iceStorage.items;
                while (left > 0f && items.Count > 0)
                {
                    PrimaryElement ice = items[0].GetComponent<PrimaryElement>();
                    Element liquid = ice.Element.IsSolid ? ice.Element.highTempTransition : ice.Element;
                    float perKg = ice.Element.IsSolid
                        ? ice.Element.specificHeatCapacity * (ice.Element.highTemp - ice.Temperature)
                            + liquid.specificHeatCapacity * (FloorTemperature - ice.Element.highTemp)
                        : liquid.specificHeatCapacity * (FloorTemperature - ice.Temperature);
                    // Water left over from the base game's fan may already be warmer than the floor.
                    perKg = Mathf.Max(perKg, 1f);
                    float melted = Mathf.Min(ice.Mass, left / perKg);
                    int germs = (int)(ice.DiseaseCount * (melted / ice.Mass));
                    fan.liquidStorage.AddLiquid(liquid.id, melted, FloorTemperature, ice.DiseaseIdx, germs, keep_zero_mass: true, do_disease_transfer: false);
                    left -= melted * perKg;
                    if (ice.Mass - melted < Crumb)
                    {
                        fan.iceStorage.ConsumeIgnoringDisease(ice.gameObject);
                    }
                    else
                    {
                        ice.ModifyDiseaseCount(-germs, "IceFanRework.Absorb");
                        ice.Mass -= melted;
                    }
                }
                fan.UpdateMeter();
                return kilojoules > 0f ? kilojoules - left : 0f;
            }

            private void SpillWithoutPipe()
            {
                float held = fan.liquidStorage.MassStored();
                if (held <= 0f || (outputCell != Grid.InvalidCell && Game.Instance.liquidConduitFlow.HasConduit(outputCell)))
                {
                    return;
                }
                if (held >= SpillMass || fan.iceStorage.IsEmpty())
                {
                    fan.liquidStorage.DropAll(vent_gas: false, dump_liquid: true);
                }
            }

            private void OnConduitUpdate(float dt)
            {
                try
                {
                    ConduitFlow flow = Game.Instance.liquidConduitFlow;
                    if (!flow.HasConduit(outputCell))
                    {
                        return;
                    }
                    List<GameObject> items = fan.liquidStorage.items;
                    for (int i = 0; i < items.Count; i++)
                    {
                        PrimaryElement water = items[i].GetComponent<PrimaryElement>();
                        if (water.Mass <= 0f || !water.Element.IsLiquid)
                        {
                            continue;
                        }
                        water.KeepZeroMassObject = true;
                        float moved = flow.AddElement(outputCell, water.ElementID, water.Mass, water.Temperature, water.DiseaseIdx, water.DiseaseCount);
                        if (moved > 0f)
                        {
                            water.ModifyDiseaseCount(-(int)(water.DiseaseCount * (moved / water.Mass)), "IceFanRework.OnConduitUpdate");
                            water.Mass -= moved;
                            return;
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("BuildingReworks.IceFan.Output", e);
                }
            }

            private static StatusItem CoolingStatus
            {
                get
                {
                    if (coolingStatus == null)
                    {
                        coolingStatus = new StatusItem("GravitasToolkit_IceFanCooling", ReworkText.IceFanCooling, ReworkText.IceFanCoolingTooltip, "",
                            StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
                        coolingStatus.resolveStringCallback = (text, data) =>
                        {
                            var body = (IceBody)data;
                            return string.Format(text, ReworkText.HeatRate(body.BodyKilowatts),
                                GameUtil.GetFormattedMass(body.fan.iceStorage.MassStored()));
                        };
                    }
                    return coolingStatus;
                }
            }

            public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
            {
                float share = CoolingShare;
                if (share <= 0f)
                {
                    return;
                }
                string ore = GameUtil.GetFormattedHeatEnergyRate(OreKilowatts * share * 1000f);
                string refined = GameUtil.GetFormattedHeatEnergyRate(RefinedKilowatts * share * 1000f);
                descriptors.Add(new Descriptor(string.Format(ReworkText.IceFanAlone, ore, refined), string.Format(ReworkText.IceFanAloneTooltip, ore, refined,
                    GameUtil.GetFormattedTemperature(FloorTemperature))));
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
