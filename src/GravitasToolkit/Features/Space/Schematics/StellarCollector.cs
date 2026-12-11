using System;
using System.Collections.Generic;
using Database;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The Stellar Collector, the vault's schematic: a rocket module (<see cref="StellarArray"/>) and a ground generator
    /// (<see cref="StellarReceiver"/>), unlocked together.
    /// - Linked while a rocket carrying an array is parked (in space, not travelling) within one hex of the sun.
    /// - While linked, each receiver on an outpost makes <see cref="ReceiverWatts"/> (one Solar Panel's peak) times the
    ///   star's light factor (red 0.75, yellow 1, blue-white 1.25), day and night; on the starting asteroid and inside
    ///   rockets it makes 0. At most <see cref="MostPerWorld"/> receivers per asteroid work; more stay idle.
    /// - Colony goal "Starlight harvest" (<see cref="StarlightHarvest"/>): receivers working on 3 different outposts at
    ///   the same time, for 10 cycles in total.
    /// The link, the receivers' share and the goal are worked out every 4 s (<see cref="SpaceSchematicsData"/>), never per
    /// frame; the receivers read the result.
    /// </summary>
    internal static class StellarCollector
    {
        public const string ArrayPart = "Stellar";
        public const float ReceiverWatts = 380f;
        public const int MostPerWorld = 2;
        public const int GoalOutposts = 3;
        public const float GoalCycles = 10f;
        public const string GoalId = "GravitasToolkit_StarlightHarvest";
        private const float SecondsPerCycle = 600f;

        public static readonly HashSet<StellarArray> Arrays = new HashSet<StellarArray>();
        public static readonly HashSet<StellarReceiver> Receivers = new HashSet<StellarReceiver>();

        /// <summary>An array is parked next to the sun.</summary>
        public static bool Linked { get; private set; }

        /// <summary>What a working receiver makes now.</summary>
        public static float Watts { get; private set; }

        private static readonly Dictionary<int, int> perWorld = new Dictionary<int, int>();
        private static readonly HashSet<int> powered = new HashSet<int>();
        private static readonly List<StellarReceiver> ordered = new List<StellarReceiver>();

        public static void Forget()
        {
            Arrays.Clear();
            Receivers.Clear();
            Linked = false;
            Watts = 0f;
        }

        /// <summary>Every 4 s: the link, which receivers work, the goal.</summary>
        public static void Tick(SpaceSchematicsData data, float dt)
        {
            SpaceColonyData colony = SpaceColonyData.Instance;
            bool star = colony != null && colony.HasStar;
            bool linked = false;
            foreach (StellarArray array in Arrays)
            {
                array.Check(star);
                linked |= array.NearSun;
            }
            Linked = linked;
            Watts = linked ? ReceiverWatts * SpaceRules.StarFactor(colony.Star) : 0f;

            perWorld.Clear();
            powered.Clear();
            ordered.Clear();
            ordered.AddRange(Receivers);
            ordered.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
            int startWorld = ClusterManager.Instance != null ? ClusterManager.Instance.GetStartWorld().id : -1;
            foreach (StellarReceiver receiver in ordered)
            {
                int world = receiver.WorldId;
                ReceiverState state;
                if (world == startWorld)
                {
                    state = ReceiverState.Home;
                }
                else if (receiver.InRocket)
                {
                    state = ReceiverState.InRocket;
                }
                else
                {
                    perWorld.TryGetValue(world, out int count);
                    perWorld[world] = count + 1;
                    state = count >= MostPerWorld ? ReceiverState.TooMany : !linked ? ReceiverState.NoLink : ReceiverState.Receiving;
                    if (state == ReceiverState.Receiving && receiver.Connected)
                    {
                        powered.Add(world);
                    }
                }
                receiver.SetState(state);
            }

            if (data != null && !data.starlightDone && powered.Count >= GoalOutposts)
            {
                data.starlightSeconds += dt;
                if (data.starlightSeconds >= GoalCycles * SecondsPerCycle)
                {
                    data.starlightDone = true;
                    Log.Info("Space schematics: Starlight harvest reached");
                }
            }
        }

        /// <summary>The colony goal; added to the game's colony achievements at start (an unknown id is dropped from a save without the mod).</summary>
        public static void AddGoal()
        {
            ColonyAchievements goals = Db.Get().ColonyAchievements;
            if (goals.TryGet(GoalId) != null)
            {
                return;
            }
            goals.Add(new ColonyAchievement(GoalId, "", SpaceSchematicsText.GoalName, SpaceSchematicsText.GoalDesc, false,
                new List<ColonyAchievementRequirement> { new StarlightHarvest() }, icon: "", requiredDlcIds: DlcManager.EXPANSION1));
        }

        public static bool IsGoal(object achievement) => achievement is ColonyAchievement goal && goal.Id == GoalId;
    }

    public enum ReceiverState
    {
        NoLink,
        Receiving,
        Home,
        InRocket,
        TooMany,
    }

    /// <summary>Receivers on 3 outposts at once for 10 cycles in total (saved in SpaceSchematicsData).</summary>
    internal sealed class StarlightHarvest : ColonyAchievementRequirement
    {
        public override bool Success()
        {
            SpaceSchematicsData data = SpaceSchematicsData.Instance;
            return data != null && data.starlightDone;
        }

        public override string GetProgress(bool complete)
        {
            SpaceSchematicsData data = SpaceSchematicsData.Instance;
            float cycles = complete ? StellarCollector.GoalCycles : Mathf.Min(StellarCollector.GoalCycles, (data?.starlightSeconds ?? 0f) / 600f);
            return string.Format(SpaceSchematicsText.GoalProgressFormat, GameUtil.GetFormattedSimple(cycles, GameUtil.TimeSlice.None, "0.0"),
                StellarCollector.GoalCycles, StellarCollector.GoalOutposts);
        }
    }

    /// <summary>The array module's part: whether its rocket is parked next to the sun, shown on the module and the rocket.</summary>
    [SkipSaveFileSerialization]
    public sealed class StellarArray : KMonoBehaviour
    {
#pragma warning disable CS0649
        [MyCmpReq]
        private KSelectable selectable;
        [MyCmpGet]
        private RocketModuleCluster module;
#pragma warning restore CS0649

        public bool NearSun { get; private set; }

        private Guid statusHandle;
        private StatusItem shown;
        private KSelectable craftShowing;
        private Guid craftHandle;

        private static StatusItem relaying;
        private static StatusItem away;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (relaying == null)
            {
                relaying = new StatusItem("GravitasToolkit_StellarRelaying", SpaceSchematicsText.ArrayRelaying, SpaceSchematicsText.ArrayTooltip, "",
                    StatusItem.IconType.Info, NotificationType.Good, false, OverlayModes.None.ID);
                away = new StatusItem("GravitasToolkit_StellarAway", SpaceSchematicsText.ArrayAway, SpaceSchematicsText.ArrayTooltip, "",
                    StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
            }
            StellarCollector.Arrays.Add(this);
            Show(away);
        }

        protected override void OnCleanUp()
        {
            StellarCollector.Arrays.Remove(this);
            ShowOnCraft(null);
            base.OnCleanUp();
        }

        public void Check(bool star)
        {
            try
            {
                Clustercraft craft = module?.CraftInterface?.GetComponent<Clustercraft>();
                NearSun = star && SpaceCrew.IsStopped(craft) && AxialUtil.GetDistance(craft.Location, AxialI.ZERO) <= 1;
                Show(NearSun ? relaying : away);
                ShowOnCraft(NearSun ? craft.GetComponent<KSelectable>() : null);
            }
            catch (Exception e)
            {
                NearSun = false;
                Log.WarnOnce("SpaceSchematics.StellarArray", e);
            }
        }

        private void Show(StatusItem item)
        {
            if (shown == item)
            {
                return;
            }
            if (statusHandle != Guid.Empty)
            {
                selectable.RemoveStatusItem(statusHandle);
            }
            statusHandle = selectable.AddStatusItem(item, this);
            shown = item;
        }

        private void ShowOnCraft(KSelectable craft)
        {
            if (craft == craftShowing)
            {
                return;
            }
            if (craftShowing != null)
            {
                craftShowing.RemoveStatusItem(craftHandle);
            }
            craftShowing = craft;
            craftHandle = craft != null ? craft.AddStatusItem(relaying, this) : Guid.Empty;
        }
    }

    /// <summary>Stellar Relay Receiver: makes power on an outpost while the array is linked (<see cref="StellarCollector"/>).</summary>
    public sealed class StellarReceiver : Generator
    {
        private ReceiverState state = ReceiverState.NoLink;
        private bool stateShown;
        private Guid statusHandle;
        private KBatchedAnimController anim;

        private static StatusItem receiving;
        private static StatusItem noLink;
        private static StatusItem home;
        private static StatusItem inRocket;
        private static StatusItem tooMany;

        public int WorldId { get; private set; } = -1;
        public bool InRocket { get; private set; }
        public bool Connected => CircuitID != ushort.MaxValue;

        private static StatusItem Make(string id, string name, NotificationType type)
        {
            return new StatusItem(id, name, SpaceSchematicsText.ReceiverTooltip, "", StatusItem.IconType.Info, type, false, OverlayModes.Power.ID);
        }

        public override void OnSpawn()
        {
            base.OnSpawn();
            if (receiving == null)
            {
                receiving = Make("GravitasToolkit_StellarReceiving", SpaceSchematicsText.ReceivingFormat, NotificationType.Good);
                receiving.resolveStringCallback = (text, data) => string.Format(SpaceSchematicsText.ReceivingFormat, GameUtil.GetFormattedWattage(StellarCollector.Watts));
                noLink = Make("GravitasToolkit_StellarNoLink", SpaceSchematicsText.ReceiverNoLink, NotificationType.Neutral);
                home = Make("GravitasToolkit_StellarHome", SpaceSchematicsText.ReceiverHome, NotificationType.BadMinor);
                inRocket = Make("GravitasToolkit_StellarInRocket", SpaceSchematicsText.ReceiverInRocket, NotificationType.BadMinor);
                tooMany = Make("GravitasToolkit_StellarTooMany", SpaceSchematicsText.ReceiverTooManyFormat, NotificationType.BadMinor);
                tooMany.resolveStringCallback = (text, data) => string.Format(SpaceSchematicsText.ReceiverTooManyFormat, StellarCollector.MostPerWorld);
            }
            anim = GetComponent<KBatchedAnimController>();
            int cell = Grid.PosToCell(this);
            WorldContainer world = Grid.IsValidCell(cell) ? ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]) : null;
            WorldId = world != null ? world.id : -1;
            InRocket = world != null && world.IsModuleInterior;
            StellarCollector.Receivers.Add(this);
            SetState(state);
        }

        public override void OnCleanUp()
        {
            StellarCollector.Receivers.Remove(this);
            base.OnCleanUp();
        }

        /// <summary>From the 4 s tick: what this receiver does now.</summary>
        public void SetState(ReceiverState next)
        {
            if (stateShown && next == state)
            {
                return;
            }
            state = next;
            stateShown = true;
            StatusItem item;
            switch (next)
            {
                case ReceiverState.Receiving: item = receiving; break;
                case ReceiverState.Home: item = home; break;
                case ReceiverState.InRocket: item = inRocket; break;
                case ReceiverState.TooMany: item = tooMany; break;
                default: item = noLink; break;
            }
            if (statusHandle != Guid.Empty)
            {
                selectable.RemoveStatusItem(statusHandle);
            }
            statusHandle = selectable.AddStatusItem(item, this);
            if (anim != null)
            {
                if (next == ReceiverState.Receiving)
                {
                    anim.Play("working_loop", KAnim.PlayMode.Loop);
                }
                else
                {
                    anim.Play("off");
                }
            }
        }

        public override void EnergySim200ms(float dt)
        {
            base.EnergySim200ms(dt);
            operational.SetFlag(wireConnectedFlag, Connected);
            if (!operational.IsOperational)
            {
                return;
            }
            float watts = state == ReceiverState.Receiving ? StellarCollector.Watts : 0f;
            operational.SetActive(watts > 0f);
            if (watts > 0f)
            {
                GenerateJoules(watts * dt);
            }
        }
    }

    /// <summary>Stellar Collector Array: the Solar Panel Module's set-up (and saved as one), plus <see cref="StellarArray"/>.</summary>
    public sealed class StellarArraySchematicConfig : IBuildingConfig
    {
        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.StellarArray, SpaceSchematicsText.ArrayName, SpaceSchematicsText.ArrayDesc,
                string.Format(SpaceSchematicsText.ArrayEffectFormat, StellarCollector.MostPerWorld));
            // Same slots and masses as the Solar Panel Module it is saved as (the game refunds by its own def's masses).
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.StellarArray, 3, 1, "rocket_solar_panel_module_kanim", 1000, 30f,
                BUILDINGS.ROCKETRY_MASS_KG.HOLLOW_TIER1, MATERIALS.GLASSES, 9999f,
                BuildLocationRule.Anywhere, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER2);
            BuildingTemplates.CreateRocketBuildingDef(def);
            def.DefaultAnimState = "grounded";
            def.AttachmentSlotTag = GameTags.Rocket;
            def.GeneratorWattageRating = SolarPanelModuleConfig.MAX_WATTS;
            def.GeneratorBaseCapacity = def.GeneratorWattageRating;
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.ForegroundLayer = Grid.SceneLayer.Front;
            def.OverheatTemperature = 2273.15f;
            def.Floodable = false;
            def.PowerInputOffset = new CellOffset(-1, 0);
            def.PowerOutputOffset = new CellOffset(-1, 0);
            def.ObjectLayer = ObjectLayer.Building;
            def.RequiresPowerOutput = true;
            def.UseWhitePowerOutputConnectorColour = true;
            def.CanMove = true;
            def.Cancellable = false;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            new SolarPanelModuleConfig().ConfigureBuildingTemplate(go, prefab_tag);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            new SolarPanelModuleConfig().DoPostConfigureComplete(go);
            go.AddOrGet<GravitasRocketPart>().part = StellarCollector.ArrayPart;
        }
    }

    /// <summary>Stellar Relay Receiver: a 1 by 3 mast (the Landing Beacon's art), a generator of ours.</summary>
    public sealed class StellarReceiverSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 200f, 50f };

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.StellarReceiver, SpaceSchematicsText.ReceiverName, SpaceSchematicsText.ReceiverDesc,
                string.Format(SpaceSchematicsText.ReceiverEffectFormat, GameUtil.GetFormattedWattage(StellarCollector.ReceiverWatts), StellarCollector.MostPerWorld));
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.StellarReceiver, 1, 3, "landing_beacon_kanim", 30, 60f,
                Masses, new[] { MATERIALS.REFINED_METALS[0], MATERIALS.GLASSES[0] }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            def.DefaultAnimState = "off";
            def.GeneratorWattageRating = StellarCollector.ReceiverWatts * 1.25f;
            def.GeneratorBaseCapacity = def.GeneratorWattageRating;
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.RequiresPowerOutput = true;
            def.PowerOutputOffset = new CellOffset(0, 0);
            def.ViewMode = OverlayModes.Power.ID;
            def.Floodable = false;
            def.AudioCategory = "Metal";
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            KPrefabID id = go.GetComponent<KPrefabID>();
            id.AddTag(RoomConstraints.ConstraintTags.IndustrialMachinery);
            id.AddTag(RoomConstraints.ConstraintTags.PowerBuilding);
            id.AddTag(RoomConstraints.ConstraintTags.GeneratorType);
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<Operational>();
            Prioritizable.AddRef(go);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<StellarReceiver>().powerDistributionOrder = 9;
            SchematicBuildings.TintPrefab(go);
        }
    }
}
