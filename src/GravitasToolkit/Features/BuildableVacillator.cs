using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player build a Neural Vacillator. In the base game it exists only as a world-generation
    /// ruin (<see cref="GeneShufflerConfig"/>, an entity, not a building) with one charge.
    ///
    /// The buildable one is a separate building def that reuses the ruin's own components (the
    /// <see cref="GeneShuffler"/> workable, its side screen, status items, chore and animation), so the
    /// ruins and the saves that contain them are untouched.
    ///
    /// Balance: the building only removes the luck of the map and the walk to the ruin, not the
    /// scarcity. It is built empty, and charges still come only from where the game gives them
    /// (rare loot of Starmap missions in the base game, the Artifact Analysis Station in Spaced Out).
    /// The game's own per-Duplicant rules stay: each use gives one of four traits the Duplicant lacks,
    /// and a Duplicant with all four gains nothing and the charge is kept. A charged Vacillator gives
    /// its charge back as a Vacillator Recharge when deconstructed, so moving one costs nothing.
    ///
    /// Saves: the def is always registered; with the option off it is hidden (no menu entry, no research
    /// item) and built ones keep working, deconstruct normally and return their charge. Without the mod
    /// the game skips the unknown prefab on load (a warning in the log): built Vacillators and
    /// construction sites disappear with their materials and charge.
    ///
    /// Mirrored (RotateBuildings gives it FlipH): the Duplicant works from the origin cell, which a mirror keeps, and
    /// StandardWorker faces a worker left at a FlipH Rotatable, which mirrors the seated anim about that cell; the
    /// machine's art and its "_fg" layer are flipped by Rotatable (KAnimLayering copies FlipX). So all of it follows.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:GeneShuffler", Tags = FeatureTags.AddsBuildings | FeatureTags.ChangesBalance, IdeaBy = "Sanchozz", IdeaMod = "Buildable Neural Vacillator")]
    internal sealed class BuildableVacillator : Feature
    {
        // The name and description are the game's own (localised) text for the ruin; only the effect line is ours.
        private static LocString EffectFormat = "Gives one Duplicant a random positive trait they do not have yet, using up its charge.\n\nBuilt empty: deliver a {0} before first use. A charged {1} returns its recharge when deconstructed.";

        // Stations menu, next to the Skill Scrubber: the other building that alters a Duplicant's mind.
        private const string PlanCategory = "Equipment";
        private const string PlanNeighbour = "ResetSkillsStation";
        private const string PlanSubcategoryFallback = "industrialstation";

        // Micro-Targeted Medicine: the last technology of the medicine branch in both research trees
        // (tier 4). A later gate would add a delay but no scarcity: the building is useless until a
        // recharge arrives, and recharges come later still (Starmap missions in the base game, the
        // Artifact Analysis Station at tier 5 in Spaced Out).
        private const string TechId = "MedicineIV";
        private const string TechFallbackItem = "AdvancedDoctorStation";

        private static BuildableVacillator instance;

        public BuildableVacillator()
        {
            instance = this;
        }

        public override string Id => "BuildableVacillator";

        public override string[] ConflictingMods => new[] { "Sanchozz.ONIMods.BuildableGeneShuffler" };

        public override bool IsWanted(Options options) => options.BuildableVacillator;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)),
                nameof(LoadGeneratedBuildings_Prefix), "GeneratedBuildings.LoadGeneratedBuildings");
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)),
                nameof(Db_Initialize_Postfix), "Db.Initialize");
            KeepWhileOff();
        }

        /// <summary>Whatever the option: built Vacillators must keep working (the prefix acts on them only).</summary>
        protected override void KeepWhileOff()
        {
            Prefix(AccessTools.Method(typeof(GeneShuffler), nameof(GeneShuffler.ActivateChore)),
                nameof(ActivateChore_Prefix), "GeneShuffler.ActivateChore");
        }

        /// <summary>
        /// The game makes the errand as WorkChore&lt;Workable&gt; and sets the work time through GetComponent&lt;Workable&gt;():
        /// on the ruin GeneShuffler is the only Workable, but a building also has Deconstructable (and Repairable)
        /// first, so the Duplicant would work the Deconstructable (status "Deconstructing", endlessly, as its work time
        /// was set to infinity) and never use the machine. For the built Vacillator the same
        /// errand is made typed to GeneShuffler.
        /// </summary>
        private static bool ActivateChore_Prefix(GeneShuffler __instance)
        {
            try
            {
                if (__instance == null || __instance.chore != null || __instance.GetComponent<VacillatorChargeReturn>() == null)
                {
                    return true;
                }
                GeneShuffler shuffler = __instance;
                shuffler.SetWorkTime(float.PositiveInfinity);
                shuffler.chore = new WorkChore<GeneShuffler>(Db.Get().ChoreTypes.GeneShuffle, shuffler, null, run_until_complete: true,
                    on_complete: _ => shuffler.CompleteChore(), on_begin: null, on_end: null, allow_in_red_alert: true,
                    schedule_block: null, ignore_schedule_block: false, only_when_operational: true,
                    override_anims: Assets.GetAnim("anim_interacts_neuralvacillator_kanim"), is_preemptable: false,
                    allow_in_context_menu: true, allow_prioritization: false, priority_class: PriorityScreen.PriorityClass.high);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableVacillator.ActivateChore", e);
                return true;
            }
        }

        protected override void OnActiveChanged()
        {
            BuildingDef def = Assets.GetBuildingDef(BuildableVacillatorConfig.ID);
            if (def != null)
            {
                def.ShowInBuildMenu = ShowInBuildMenu;
            }
        }

        /// <summary>Whether the menu entry and the research item were added at start-up (the option was on then).</summary>
        private static bool addedAtStart;

        /// <summary>Read by the building config when the game registers it.</summary>
        internal static bool ShowInBuildMenu => instance != null && instance.Active && addedAtStart;

        /// <summary>Called by the config before the game reads the building's names (the game's strings are localised by then).</summary>
        internal static void AddStrings()
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + BuildableVacillatorConfig.ID.ToUpperInvariant();
            string name = STRINGS.UI.StripLinkFormatting(STRINGS.BUILDINGS.PREFABS.GENESHUFFLER.NAME);
            string recharge = STRINGS.UI.StripLinkFormatting(STRINGS.ITEMS.INDUSTRIAL_PRODUCTS.GENE_SHUFFLER_RECHARGE.NAME);
            Strings.Add(key + ".NAME", STRINGS.UI.FormatAsLink(name, BuildableVacillatorConfig.ID));
            Strings.Add(key + ".DESC", STRINGS.BUILDINGS.PREFABS.GENESHUFFLER.DESC);
            Strings.Add(key + ".EFFECT", string.Format(EffectFormat,
                STRINGS.UI.FormatAsLink(recharge, GeneShufflerRechargeConfig.ID), name));
        }

        private static void LoadGeneratedBuildings_Prefix()
        {
            try
            {
                if (instance == null || !instance.Active)
                {
                    return;
                }
                addedAtStart = true;
                Dictionary<string, string> sorting = TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
                if (!sorting.TryGetValue(PlanNeighbour, out string subcategory))
                {
                    subcategory = PlanSubcategoryFallback;
                }
                if (!sorting.ContainsKey(BuildableVacillatorConfig.ID))
                {
                    sorting.Add(BuildableVacillatorConfig.ID, subcategory);
                }
                ModUtil.AddBuildingToPlanScreen(PlanCategory, BuildableVacillatorConfig.ID, subcategory, PlanNeighbour);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableVacillator.PlanScreen", e);
            }
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                if (instance == null || !instance.Active)
                {
                    return;
                }
                Tech tech = Db.Get().Techs.TryGet(TechId);
                if (tech == null)
                {
                    foreach (Tech candidate in Db.Get().Techs.resources)
                    {
                        if (candidate.unlockedItemIDs.Contains(TechFallbackItem))
                        {
                            tech = candidate;
                            break;
                        }
                    }
                }
                if (tech != null && !tech.unlockedItemIDs.Contains(BuildableVacillatorConfig.ID))
                {
                    tech.unlockedItemIDs.Add(BuildableVacillatorConfig.ID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableVacillator.Tech", e);
            }
        }
    }

    /// <summary>The buildable Neural Vacillator. Found by the game like any building config.</summary>
    public sealed class BuildableVacillatorConfig : IBuildingConfig
    {
        /// <summary>Saved as the prefab tag of built ones and their construction sites: never rename.</summary>
        public const string ID = "GravitasToolkit_GeneShuffler";

        // Recipe: late materials available in every game configuration. Steel needs the Metal Refinery
        // and lime; Plastic needs the Polymer Press (or Spaced Out's alternatives); Diamond is the rare
        // part, as for the Monument's top (natural deposits and Starmap loot in the base game, the
        // Diamond Press in Spaced Out). The ruin itself weighs 2000 kg.
        private static readonly string[] Materials =
        {
            SimHashes.Steel.ToString(),
            MATERIALS.PLASTICS[0],
            SimHashes.Diamond.ToString(),
        };
        private static readonly float[] Masses = { 800f, 400f, 100f };
        private const float ConstructionTime = 120f;
        private const int HitPoints = 100;

        /// <summary>
        /// Registered whatever the option, so Vacillators a colony already has still load and work. Off at start-up it
        /// is only hidden: not in the build menu, the research tree or the codex.
        /// </summary>
        public override BuildingDef CreateBuildingDef()
        {
            BuildableVacillator.AddStrings();
            // Same footprint, art, decor and noise as the ruin. No power: the ruin needs none.
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 4, 3, "geneshuffler_kanim", HitPoints, ConstructionTime,
                Masses, Materials, 1600f, BuildLocationRule.OnFloor,
                TUNING.BUILDINGS.DECOR.BONUS.TIER0, NOISE_POLLUTION.NOISY.TIER0);
            def.AudioCategory = "Metal";
            def.AudioSize = "large";
            // The ruin draws the machine behind the Duplicant sitting in it and its "_fg" parts in front.
            def.SceneLayer = Grid.SceneLayer.BuildingBack;
            def.ForegroundLayer = Grid.SceneLayer.BuildingFront;
            def.ShowInBuildMenu = BuildableVacillator.ShowInBuildMenu;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            KPrefabID id = go.GetComponent<KPrefabID>();
            id.AddTag(RoomConstraints.ConstraintTags.IndustrialMachinery);
            id.AddTag(GameTags.NotRoomAssignable);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            // The ruin's components (GeneShufflerConfig), without its lore, Gravitas tag or demolition.
            go.AddOrGet<Notifier>();
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<Prioritizable>();
            Ownable ownable = go.AddOrGet<Ownable>();
            ownable.slotID = Db.Get().AssignableSlots.GeneShuffler.Id;
            Storage storage = go.AddOrGet<Storage>();
            storage.dropOnLoad = true;
            ManualDeliveryKG delivery = go.AddOrGet<ManualDeliveryKG>();
            delivery.SetStorage(storage);
            delivery.choreTypeIDHash = Db.Get().ChoreTypes.MachineFetch.IdHash;
            delivery.RequestedItemTag = GeneShufflerRechargeConfig.tag;
            delivery.refillMass = 1f;
            delivery.MinimumMass = 1f;
            delivery.capacity = 1f;
            GeneShuffler shuffler = go.AddOrGet<GeneShuffler>();
            shuffler.workLayer = Grid.SceneLayer.Building;
            // Built empty. The prefab value is copied to each new building; a loaded one gets its saved
            // value back from the save, so this only affects ones finished from now on.
            shuffler.IsConsumed = true;
            go.AddOrGet<VacillatorChargeReturn>();
        }
    }

    /// <summary>Gives back the charge of a charged Vacillator as a Vacillator Recharge when it is deconstructed.</summary>
    [SkipSaveFileSerialization]
    public sealed class VacillatorChargeReturn : KMonoBehaviour
    {
#pragma warning disable CS0649 // Filled in by the game when the component spawns.
        [MyCmpReq]
        private GeneShuffler shuffler;
#pragma warning restore CS0649

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.DeconstructComplete, OnDeconstructComplete);
        }

        private void OnDeconstructComplete(object data)
        {
            try
            {
                // IsConsumed is set the moment a trait is given, so a Vacillator whose Duplicant was
                // interrupted mid-session still counts as charged. A recharge sitting in its storage
                // is dropped by the storage itself.
                if (shuffler == null || shuffler.IsConsumed)
                {
                    return;
                }
                shuffler.IsConsumed = true;
                GameObject prefab = Assets.GetPrefab(GeneShufflerRechargeConfig.tag);
                if (prefab == null)
                {
                    return;
                }
                Vector3 position = Grid.CellToPosCCC(Grid.PosToCell(this), Grid.SceneLayer.Ore);
                GameObject recharge = GameUtil.KInstantiate(prefab, position, Grid.SceneLayer.Ore);
                recharge.SetActive(true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableVacillator.Deconstruct", e);
            }
        }
    }
}
