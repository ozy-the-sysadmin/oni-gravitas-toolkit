using System;
using System.Collections.Generic;
using KSerialization;
using TemplateClasses;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The three rocket parts a schematic unlocks: the Gravitas Drillcone, the Radiation Collector Module and the Large
    /// Gravitas Habitat. Each is built from the game's own module of the same size and set-up (Drillcone, Solar Panel
    /// Module, Spacefarer Module), with the same material slots and masses, plus a saved <see cref="GravitasRocketPart"/>
    /// that carries what differs (name, art, drilling speed, radbolt collection).
    ///
    /// A finished one is written to the save as that game module (<see cref="BeforeSave"/>): a rocket loaded without the
    /// mod keeps every module, so no crew is ever shut in a habitat with no door; the habitat keeps its large cabin, the
    /// drillcone drills at the game's speed, the collector is a Solar Panel Module. Loaded with the mod, the game module
    /// gets its <see cref="GravitasRocketPart"/> back from the save and works as ours again. Construction sites stay ours
    /// (lost without the mod, like any modded building site).
    /// </summary>
    internal static class RocketParts
    {
        public const string NoseconePart = "Nosecone";
        public const string CollectorPart = "Collector";
        public const string HabitatPart = "Habitat";
        /// <summary>The Radiation Collector Module's own art, in the Solar Panel Module's place (tools/SpaceArt/collector_module.py).</summary>
        public const string CollectorArt = "gt_collector_module_kanim";
        /// <summary>The Gravitas Drillcone's own art, in the Drillcone's place (tools/SpaceArt/drillcone.py); its meter stays the game's.</summary>
        public const string DrillconeArt = "gt_drillcone_kanim";
        public const string DrillconeGameArt = "rocket_nosecone_gathering_kanim";
        /// <summary>
        /// The Large Gravitas Habitat's still symbols (tools/SpaceArt/habitat.py), laid over the game habitat's own, whose
        /// door and gas anims stay.
        /// </summary>
        public const string HabitatArt = "gt_habitat_kanim";
        public static readonly string[] HabitatSymbols = { "part", "windows", "floor", "railing_fg" };

        /// <summary>Our module and the game module it is saved as.</summary>
        public static readonly KeyValuePair<string, string>[] SavedAs =
        {
            new KeyValuePair<string, string>(SchematicPool.Nosecone, NoseconeHarvestConfig.ID),
            new KeyValuePair<string, string>(SchematicPool.Collector, SolarPanelModuleConfig.ID),
            new KeyValuePair<string, string>(SchematicPool.Habitat, HabitatModuleMediumConfig.ID),
        };

        public const float DrillSpeed = 1.25f;
        /// <summary>Diamond per kg drilled: 0.04 against the game's 0.05.</summary>
        public const float DiamondUse = 0.8f;

        /// <summary>Gravitas drillcones in the colony (the drilling patches look them up).</summary>
        public static readonly HashSet<GameObject> FastDrills = new HashSet<GameObject>();

        /// <summary>
        /// Kg per second a drillcone takes while drilling: the def's speed, a Gravitas Drillcone's 25 % more, and the space
        /// traits' and bonuses' factor (both applied to the drilling tick's time).
        /// </summary>
        public static float HarvestPerSecond(ResourceHarvestModule.StatesInstance drill)
        {
            float speed = drill.def.harvestSpeed * SpaceTraits.HarvestRate(drill);
            return FastDrills.Contains(drill.gameObject) ? speed * DrillSpeed : speed;
        }

        public static void Forget()
        {
            FastDrills.Clear();
            moved.Clear();
            createdKeys.Clear();
        }

        /// <summary>The game modules may come back from a save with our component: let the game add it to them then.</summary>
        /// <summary>
        /// The drilling status line shows the def's speed, shared with the game's drillcone: a Gravitas one shows its own.
        /// </summary>
        public static void ShowDrillSpeed()
        {
            StatusItem item = Db.Get().BuildingStatusItems.SpacePOIHarvesting;
            Func<string, object, string> game = item.resolveStringCallback;
            if (game == null)
            {
                return;
            }
            item.resolveStringCallback = (str, data) =>
            {
                string text = game(str, data);
                if (data is ResourceHarvestModule.StatesInstance smi && FastDrills.Contains(smi.gameObject))
                {
                    text = text.Replace(GameUtil.GetFormattedMass(smi.def.harvestSpeed, GameUtil.TimeSlice.PerSecond),
                        GameUtil.GetFormattedMass(smi.def.harvestSpeed * DrillSpeed, GameUtil.TimeSlice.PerSecond));
                }
                return text;
            };
        }

        public static void KeepOnGameModules()
        {
            foreach (KeyValuePair<string, string> pair in SavedAs)
            {
                BuildingDef def = Assets.GetBuildingDef(pair.Value);
                if (def != null)
                {
                    PrefabComponents.KeepIfSaved<GravitasRocketPart>(def.BuildingComplete);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Saved as the game's modules
        // ------------------------------------------------------------------------------------------------

        private static readonly List<KeyValuePair<Tag, SaveLoadRoot>> moved = new List<KeyValuePair<Tag, SaveLoadRoot>>();
        private static readonly List<Tag> createdKeys = new List<Tag>();

        /// <summary>While the save is written: our finished modules sit in the game module's list, so they are written under its name.</summary>
        public static void BeforeSave()
        {
            Dictionary<Tag, List<SaveLoadRoot>> lists = SaveLoader.Instance?.saveManager?.GetLists();
            if (lists == null)
            {
                return;
            }
            foreach (KeyValuePair<string, string> pair in SavedAs)
            {
                Tag ours = new Tag(pair.Key);
                Tag game = new Tag(pair.Value);
                if (!lists.TryGetValue(ours, out List<SaveLoadRoot> list) || list.Count == 0)
                {
                    continue;
                }
                if (!lists.TryGetValue(game, out List<SaveLoadRoot> target))
                {
                    target = new List<SaveLoadRoot>();
                    lists[game] = target;
                    createdKeys.Add(game);
                }
                foreach (SaveLoadRoot root in list)
                {
                    target.Add(root);
                    moved.Add(new KeyValuePair<Tag, SaveLoadRoot>(ours, root));
                }
                list.Clear();
            }
        }

        public static void AfterSave()
        {
            if (moved.Count == 0 && createdKeys.Count == 0)
            {
                return;
            }
            Dictionary<Tag, List<SaveLoadRoot>> lists = SaveLoader.Instance?.saveManager?.GetLists();
            if (lists != null)
            {
                foreach (KeyValuePair<Tag, SaveLoadRoot> entry in moved)
                {
                    Tag game = new Tag(GameModuleOf(entry.Key.Name));
                    if (lists.TryGetValue(game, out List<SaveLoadRoot> target))
                    {
                        target.Remove(entry.Value);
                    }
                    if (!lists.TryGetValue(entry.Key, out List<SaveLoadRoot> ours))
                    {
                        ours = new List<SaveLoadRoot>();
                        lists[entry.Key] = ours;
                    }
                    ours.Add(entry.Value);
                }
                foreach (Tag key in createdKeys)
                {
                    if (lists.TryGetValue(key, out List<SaveLoadRoot> list) && list.Count == 0)
                    {
                        lists.Remove(key);
                    }
                }
            }
            moved.Clear();
            createdKeys.Clear();
        }

        private static string GameModuleOf(string ours)
        {
            foreach (KeyValuePair<string, string> pair in SavedAs)
            {
                if (pair.Key == ours)
                {
                    return pair.Value;
                }
            }
            return ours;
        }

        // ------------------------------------------------------------------------------------------------
        // The large habitat's cabin
        // ------------------------------------------------------------------------------------------------

        public const string HabitatTemplate = "gravitastoolkit::interiors/habitat_large";
        private const int Left = -15;
        private const int Right = 14;
        private const int Bottom = -15;
        private const int Top = 14;
        private const int PortX = 8;
        private const int LiquidPortY = Top - 3;
        private const float Kelvin = 293.15f;

        private static TemplateContainer habitatTemplate;

        /// <summary>
        /// The cabin, drawn like the game's Spacefarer cabin (habitat_medium.yaml) but filling the 32 by 32 world the game
        /// gives every rocket cabin (ROCKETRY.ROCKET_INTERIOR_SIZE, stamped at its centre) up to one cell from its edge:
        /// the game darkens that outer ring in a closed world (ClusterCoverPostFX), so walls on it would not show. 28 by 28
        /// cells are open, no steel to dig out: the hatch low on the left, the control station on
        /// the floor, gas ports in the floor, liquid ports high on the sides, a glass ceiling (the game's sunlight comes straight
        /// down from the world's top row) and five windows on each side. Rocket worlds are
        /// always placed 2 cells apart (BestFit.Rect), so no wall touches another world.
        /// </summary>
        public static TemplateContainer HabitatCabin()
        {
            if (habitatTemplate != null)
            {
                return habitatTemplate;
            }
            List<Cell> cells = new List<Cell>();
            List<Prefab> buildings = new List<Prefab>();
            List<Prefab> others = new List<Prefab>();
            for (int y = Bottom; y <= Top; y++)
            {
                for (int x = Left; x <= Right; x++)
                {
                    bool side = x == Left || x == Right;
                    bool wall = side || y == Bottom || y == Top;
                    if (!wall)
                    {
                        cells.Add(new Cell(x, y, SimHashes.Vacuum, 0f, 0f, null, 0));
                        continue;
                    }
                    string building = WallAt(x, y);
                    SimHashes element = building == RocketEnvelopeWindowTileConfig.ID ? SimHashes.Diamond : SimHashes.Steel;
                    cells.Add(new Cell(x, y, element, Kelvin, 100f, null, 0));
                    buildings.Add(new Prefab(building, Prefab.Type.Building, x, y, element, Kelvin));
                }
            }
            buildings.Add(new Prefab(RocketControlStationConfig.ID, Prefab.Type.Building, 0, Bottom + 1, SimHashes.Cuprite, Kelvin));
            others.Add(new Prefab(ClustercraftInteriorDoorConfig.ID, Prefab.Type.Other, Left, Bottom + 1, SimHashes.Unobtanium, Kelvin + 1f));
            TemplateContainer template = new TemplateContainer();
            template.Init(cells, buildings, null, null, others);
            template.name = HabitatTemplate;
            habitatTemplate = template;
            return template;
        }

        /// <summary>The wall piece at a cell of the wall ring: a port, a window (the whole ceiling, for sunlight on solar
        /// panels and beach chairs, and a band on each side) or plain wall.</summary>
        private static string WallAt(int x, int y)
        {
            bool side = x == Left || x == Right;
            if (side && y == LiquidPortY)
            {
                return x == Left ? RocketInteriorLiquidOutputPortConfig.ID : RocketInteriorLiquidInputPortConfig.ID;
            }
            if (y == Bottom && x == -PortX)
            {
                return RocketInteriorGasOutputPortConfig.ID;
            }
            if (y == Bottom && x == PortX)
            {
                return RocketInteriorGasInputPortConfig.ID;
            }
            bool window = side ? y >= -2 && y <= 2 : y == Top;
            return window ? RocketEnvelopeWindowTileConfig.ID : RocketWallTileConfig.ID;
        }
    }

    /// <summary>
    /// What makes a game rocket module one of ours; saved with it. On spawn: our name and art, and for each kind its
    /// behaviour (a faster drill, radbolt collection). Kept by the game modules only where a save holds it
    /// (<see cref="RocketParts.KeepOnGameModules"/>), so the game's own modules are untouched.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class GravitasRocketPart : KMonoBehaviour
    {
        [Serialize] public string part;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            try
            {
                string name = Name(part);
                if (name == null)
                {
                    return;
                }
                KSelectable selectable = GetComponent<KSelectable>();
                if (selectable != null)
                {
                    selectable.SetName(name);
                }
                if (part == RocketParts.CollectorPart)
                {
                    UseArt(RocketParts.CollectorArt);
                    gameObject.AddOrGet<RadiationCollector>();
                    return;
                }
                if (part == RocketParts.NoseconePart)
                {
                    UseArt(RocketParts.DrillconeArt, RocketParts.DrillconeGameArt);
                    RocketParts.FastDrills.Add(gameObject);
                    return;
                }
                if (part == RocketParts.HabitatPart)
                {
                    UseSymbols(RocketParts.HabitatArt, RocketParts.HabitatSymbols);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.RocketPart", e);
            }
        }

        /// <summary>
        /// Our art on the module, whether it is ours or loaded as the game's (saved under its name), and on its meters
        /// (made with the module's first art, before spawn) <paramref name="meterKanim"/>, or our art when null; a swapped
        /// meter plays its anim again and is told to refresh its level.
        /// </summary>
        private void UseArt(string kanim, string meterKanim = null)
        {
            KAnimFile art = Assets.GetAnim(kanim);
            KAnimFile meterArt = meterKanim == null ? art : Assets.GetAnim(meterKanim);
            KBatchedAnimController module = GetComponent<KBatchedAnimController>();
            if (art == null || meterArt == null || module == null || module.AnimFiles == null || module.AnimFiles.Length == 0)
            {
                return;
            }
            KAnimFile first = module.AnimFiles[0];
            if (first != art)
            {
                module.SwapAnims(new[] { art });
            }
            bool swapped = false;
            foreach (KBatchedAnimController meter in GetComponentsInChildren<KBatchedAnimController>(true))
            {
                if (meter != module && meter.AnimFiles != null && meter.AnimFiles.Length > 0
                    && (meter.AnimFiles[0] == first || meter.AnimFiles[0] == art) && meter.AnimFiles[0] != meterArt)
                {
                    string anim = meter.initialAnim;
                    meter.SwapAnims(new[] { meterArt });
                    meter.Play(anim, KAnim.PlayMode.Paused);
                    swapped = true;
                }
            }
            if (swapped)
            {
                Trigger((int)GameHashes.OnStorageChange);
            }
        }

        /// <summary>
        /// Our art for some symbols of the module's own kanim, which keeps its anims: on the module and on its foreground
        /// part (the "_fg" symbols, drawn by a child with the same kanim).
        /// </summary>
        private void UseSymbols(string kanim, string[] symbols)
        {
            KAnim.Build build = Assets.GetAnim(kanim)?.GetData().build;
            KBatchedAnimController module = GetComponent<KBatchedAnimController>();
            if (build == null || module == null || module.AnimFiles == null || module.AnimFiles.Length == 0)
            {
                return;
            }
            KAnimFile game = module.AnimFiles[0];
            foreach (KBatchedAnimController anim in GetComponentsInChildren<KBatchedAnimController>(true))
            {
                if (anim.AnimFiles == null || anim.AnimFiles.Length == 0 || anim.AnimFiles[0] != game)
                {
                    continue;
                }
                SymbolOverrideController overrides = anim.SetupSymbolOverriding();
                foreach (string symbol in symbols)
                {
                    KAnim.Build.Symbol source = build.GetSymbol(symbol);
                    if (source != null)
                    {
                        overrides.AddSymbolOverride(symbol, source);
                    }
                }
            }
        }

        protected override void OnCleanUp()
        {
            RocketParts.FastDrills.Remove(gameObject);
            base.OnCleanUp();
        }

        /// <summary>The part's name; null for a part this version does not have (the game module then stays plain).</summary>
        private static string Name(string part)
        {
            switch (part)
            {
                case RocketParts.NoseconePart: return STRINGS.UI.StripLinkFormatting(SpaceSchematicsText.NoseconeName);
                case RocketParts.CollectorPart: return STRINGS.UI.StripLinkFormatting(SpaceSchematicsText.CollectorName);
                case RocketParts.HabitatPart: return STRINGS.UI.StripLinkFormatting(SpaceSchematicsText.HabitatName);
                default: return null;
            }
        }
    }

    /// <summary>
    /// Radiation Collector Module: every 4 s while its rocket is in space, 0.1 radbolt per rad per cycle of the radiation
    /// at the rocket's hex (the Radbolt Generator's own rate) goes into the rocket's radbolt tanks (the Radbolt Engine).
    /// Radiation by hex: the sun's rule (<see cref="SpaceRules"/>), raised during a flare on an asteroid at or next to
    /// the hex; 150 rads in a colony without a sun.
    /// </summary>
    [SkipSaveFileSerialization]
    public sealed class RadiationCollector : KMonoBehaviour, ISim4000ms
    {
        public const float RadboltsPerRadCycle = 0.1f;
        private const float NoSunRads = 150f;
        private const float MostRads = 500f;
        private const float SecondsPerCycle = 600f;

#pragma warning disable CS0649
        [MyCmpReq]
        private KSelectable selectable;
        [MyCmpGet]
        private RocketModuleCluster module;
#pragma warning restore CS0649

        private Guid statusHandle;
        private StatusItem shown;
        /// <summary>The rocket showing our collecting line (a module in space has no panel of its own).</summary>
        private KSelectable craftShowing;
        private Guid craftHandle;
        /// <summary>Radbolts per cycle at the last check, for the status line.</summary>
        public float PerCycle { get; private set; }

        private static StatusItem collecting;
        private static StatusItem idle;
        private static StatusItem noStorage;
        private static StatusItem full;

        private static StatusItem Make(string id, string name, string tooltip)
        {
            return new StatusItem(id, name, tooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
        }

        private static void MakeStatusItems()
        {
            if (collecting != null)
            {
                return;
            }
            collecting = Make("GravitasToolkit_Collecting", SpaceSchematicsText.CollectingFormat, SpaceSchematicsText.CollectingTooltip);
            collecting.resolveStringCallback = (text, data) => data is RadiationCollector c
                ? string.Format(SpaceSchematicsText.CollectingFormat, GameUtil.GetFormattedSimple(c.PerCycle, GameUtil.TimeSlice.None, "0.0")) : text;
            idle = Make("GravitasToolkit_CollectorIdle", SpaceSchematicsText.CollectorIdle, SpaceSchematicsText.CollectingTooltip);
            noStorage = Make("GravitasToolkit_CollectorNoStorage", SpaceSchematicsText.CollectorNoStorage, SpaceSchematicsText.CollectingTooltip);
            full = Make("GravitasToolkit_CollectorFull", SpaceSchematicsText.CollectorFull, SpaceSchematicsText.CollectingTooltip);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            MakeStatusItems();
            Show(idle);
        }

        public void Sim4000ms(float dt)
        {
            try
            {
                Clustercraft craft = module?.CraftInterface?.GetComponent<Clustercraft>();
                if (craft == null || craft.Status != Clustercraft.CraftStatus.InFlight)
                {
                    PerCycle = 0f;
                    Show(idle);
                    ShowOnCraft(null);
                    return;
                }
                PerCycle = RadsAt(craft.Location) * RadboltsPerRadCycle;
                float amount = PerCycle * dt / SecondsPerCycle;
                bool anyTank = false;
                foreach (Ref<RocketModuleCluster> part in craft.ModuleInterface.ClusterModules)
                {
                    HEPFuelTank tank = part.Get()?.GetComponent<HEPFuelTank>();
                    if (tank == null)
                    {
                        continue;
                    }
                    anyTank = true;
                    if (amount > 0f)
                    {
                        amount -= tank.hepStorage.Store(amount);
                    }
                }
                StatusItem item = !anyTank ? noStorage : amount > 0f ? full : collecting;
                Show(item);
                ShowOnCraft(item == collecting ? craft.GetComponent<KSelectable>() : null);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Collector", e);
            }
        }

        private void Show(StatusItem item)
        {
            if (shown == item && statusHandle != Guid.Empty)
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
            craftHandle = craft != null ? craft.AddStatusItem(collecting, this) : Guid.Empty;
        }

        protected override void OnCleanUp()
        {
            ShowOnCraft(null);
            base.OnCleanUp();
        }

        /// <summary>Rads per cycle at a starmap hex.</summary>
        public static float RadsAt(AxialI hex)
        {
            SpaceColonyData colony = SpaceColonyData.Instance;
            if (colony == null || !colony.HasStar || ClusterGrid.Instance == null)
            {
                return NoSunRads;
            }
            float u = SpaceRules.AreaShare(new NewColony.HexPos(hex.r, hex.q), ClusterGrid.Instance.numRings);
            float rads = Mathf.Min(MostRads, SpaceRules.RadRaw(u, colony.Star));
            return rads * FlareFactor(hex);
        }

        private static float FlareFactor(AxialI hex)
        {
            float factor = 1f;
            foreach (WorldContainer world in ClusterManager.Instance.WorldContainers)
            {
                if (world == null || world.IsModuleInterior)
                {
                    continue;
                }
                AsteroidGridEntity asteroid = world.GetComponent<AsteroidGridEntity>();
                if (asteroid != null && AxialUtil.GetDistance(asteroid.Location, hex) <= 1)
                {
                    SkyEvents.Factors(world.id, out _, out float rads);
                    factor = Mathf.Max(factor, rads);
                }
            }
            return factor;
        }
    }

    /// <summary>
    /// Gravitas Drillcone: the Drillcone's set-up; faster and lighter on diamond through <see cref="GravitasRocketPart"/>,
    /// which also gives its diamond meter back the game's art.
    /// </summary>
    public sealed class GravitasNoseconeSchematicConfig : IBuildingConfig
    {
        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Nosecone, SpaceSchematicsText.NoseconeName, SpaceSchematicsText.NoseconeDesc, SpaceSchematicsText.NoseconeEffect);
            // Same slots and masses as the Drillcone it is saved as (the game refunds by its own def's masses).
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Nosecone, 5, 4, RocketParts.DrillconeArt, 1000, 60f,
                new[] { BUILDINGS.ROCKETRY_MASS_KG.NOSE_CONE_TIER2[0], 4f }, new[] { SimHashes.Steel.ToString(), "BuildingGasket" }, 9999f,
                BuildLocationRule.Anywhere, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER2);
            RocketDef(def);
            return def;
        }

        internal static void RocketDef(BuildingDef def)
        {
            BuildingTemplates.CreateRocketBuildingDef(def);
            def.AttachmentSlotTag = GameTags.Rocket;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.OverheatTemperature = 2273.15f;
            def.Floodable = false;
            def.ObjectLayer = ObjectLayer.Building;
            def.ForegroundLayer = Grid.SceneLayer.Front;
            def.attachablePosition = new CellOffset(0, 0);
            def.CanMove = true;
            def.Cancellable = false;
            def.ShowInBuildMenu = false;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            new NoseconeHarvestConfig().ConfigureBuildingTemplate(go, prefab_tag);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            new NoseconeHarvestConfig().DoPostConfigureComplete(go);
            go.AddOrGet<GravitasRocketPart>().part = RocketParts.NoseconePart;
        }
    }

    /// <summary>Radiation Collector Module: the Solar Panel Module's set-up, plus <see cref="RadiationCollector"/>.</summary>
    public sealed class RadiationCollectorSchematicConfig : IBuildingConfig
    {
        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Collector, SpaceSchematicsText.CollectorName, SpaceSchematicsText.CollectorDesc, SpaceSchematicsText.CollectorEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Collector, 3, 1, RocketParts.CollectorArt, 1000, 30f,
                BUILDINGS.ROCKETRY_MASS_KG.HOLLOW_TIER1, new[] { SimHashes.Lead.ToString() }, 9999f,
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
            go.AddOrGet<GravitasRocketPart>().part = RocketParts.CollectorPart;
        }
    }

    /// <summary>Large Gravitas Habitat: the Spacefarer Module's set-up with the large cabin (<see cref="RocketParts.HabitatCabin"/>).</summary>
    public sealed class LargeHabitatSchematicConfig : IBuildingConfig
    {
        private readonly HabitatModuleMediumConfig game = new HabitatModuleMediumConfig();

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Habitat, SpaceSchematicsText.HabitatName, SpaceSchematicsText.HabitatDesc, SpaceSchematicsText.HabitatEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Habitat, 5, 4, "rocket_habitat_medium_module_kanim", 1000, 60f,
                BUILDINGS.ROCKETRY_MASS_KG.DENSE_TIER1, new[] { SimHashes.Steel.ToString() }, 9999f,
                BuildLocationRule.Anywhere, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER2);
            GravitasNoseconeSchematicConfig.RocketDef(def);
            def.RequiresPowerInput = false;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            game.ConfigureBuildingTemplate(go, prefab_tag);
            go.GetComponent<ClustercraftExteriorDoor>().interiorTemplateName = RocketParts.HabitatTemplate;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            game.DoPostConfigureComplete(go);
            go.AddOrGet<GravitasRocketPart>().part = RocketParts.HabitatPart;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            game.DoPostConfigurePreview(def, go);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            game.DoPostConfigureUnderConstruction(go);
        }
    }
}
