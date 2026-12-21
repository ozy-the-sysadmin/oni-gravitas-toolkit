using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ProcGen;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.NewColony
{
    /// <summary>
    /// "New colony": the main menu's New Game opens one window (<see cref="Ui.NcWindow"/>)
    /// in place of the game's setup screens, where a whole colony is set up: cluster and style, seed, starmap
    /// (radius, any asteroid or point of interest on any hex), asteroids (any world, copies allowed, sizes,
    /// traits, meteor showers, light, radiation, geysers, landmarks), story traits and set-pieces, game
    /// settings, content and remixes. Start writes the game's settings and generates exactly that; Duplicant
    /// selection is the game's own. Only technical limits apply (see ColonyValidation).
    ///
    /// Through "Use the game's setup screens" the game's own flow runs and
    /// no generation hook acts (they only act on an armed setup). Option id stays "ClusterSetup".
    /// Also hosts the Demolior, Geothermal Heat Pump and Finding Minnow scenario story traits, and keeps the game's
    /// own story traits from failing a generation (left out when no asteroid has room; also through the game's
    /// own setup screens), and aims Demolior on the starmap at its event's asteroid rather than world 0.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:codexIconBiome|sprite:icon_asteroid_type", Summary = "New Game opens one window to set up the whole colony: cluster, seed, starmap, asteroids, story traits and settings.", IdeaBy = "Sgt_Imalas", IdeaMod = "Cluster Generation Manager", Stage = FeatureStage.Beta)]
    internal sealed class NewColonyFeature : ScenarioTraitHost
    {
        private static NewColonyFeature instance;
        private static readonly ColonyService service = new ColonyService();

        /// <summary>The service the window uses; null while the option is off.</summary>
        public static ColonyService Service => IsActive ? service : null;

        public NewColonyFeature()
        {
            instance = this;
        }

        public override string Id => "ClusterSetup";

        public override string[] ConflictingMods => new[] { "ClusterTraitGenerationManager" };

        public override bool IsWanted(Options options) => options.ClusterSetup;

        private static bool IsActive => instance != null && instance.Active;

        protected override void OnActiveChanged()
        {
            if (!IsActive)
            {
                ColonyGeneration.Disarm();
            }
        }

        protected override void InstallPatches()
        {
            ColonyGeneration.Active = () => IsActive;
            InstallScenarioHost();
            RegisterScenarioTrait(DemoliorStoryTrait.Create(() => IsActive));
            RegisterScenarioTrait(GeothermalStoryTrait.Create(() => IsActive));
            RegisterScenarioTrait(MinnowStoryTrait.Create(() => IsActive));
            KeepGameStoryTraitsNonFatal(() => IsActive);
            BiomeRemixes.Install(this, () => IsActive);
            OwnGeyserTemplates.Install(this, () => IsActive);

            Prefix(AccessTools.Method(typeof(MainMenu), nameof(MainMenu.NewGame)), nameof(MainMenu_NewGame_Prefix), "MainMenu.NewGame");
            Postfix(AccessTools.Method(typeof(MainMenu), nameof(MainMenu.OnSpawn)), nameof(MainMenu_OnSpawn_Postfix), "MainMenu.OnSpawn");
            Prefix(AccessTools.Method(typeof(ProcGenGame.WorldgenMixing), nameof(ProcGenGame.WorldgenMixing.DoWorldMixing)),
                nameof(DoWorldMixing_Prefix), "WorldgenMixing.DoWorldMixing");
            Prefix(AccessTools.Constructor(typeof(ProcGenGame.WorldGen), new[] { typeof(WorldPlacement), typeof(int), typeof(List<string>), typeof(List<string>), typeof(bool) }),
                nameof(WorldGen_Ctor_Prefix), "WorldGen(WorldPlacement, int, List<string>, List<string>, bool)");
            MethodBase clusterCtor = AccessTools.Constructor(typeof(ProcGenGame.Cluster),
                new[] { typeof(string), typeof(int), typeof(List<string>), typeof(bool), typeof(bool), typeof(bool) });
            Postfix(clusterCtor, nameof(Cluster_Ctor_First_Postfix), "Cluster(string, int, List<string>, bool, bool, bool)");
            Postfix(clusterCtor, nameof(Cluster_Ctor_Last_Postfix), "Cluster(string, int, List<string>, bool, bool, bool)");
            Prefix(AccessTools.Method(typeof(ProcGenGame.Cluster), nameof(ProcGenGame.Cluster.AssignClusterLocations)),
                nameof(AssignClusterLocations_Prefix), "Cluster.AssignClusterLocations");
            Prefix(AccessTools.Method(typeof(ClusterManager), nameof(ClusterManager.OnWorldGenComplete)), nameof(OnWorldGenComplete_Prefix), "ClusterManager.OnWorldGenComplete");
            Prefix(AccessTools.Method(typeof(WorldContainer), nameof(WorldContainer.SetWorldDetails)), nameof(SetWorldDetails_Prefix), "WorldContainer.SetWorldDetails");
            Postfix(AccessTools.Method(typeof(HarvestablePOIConfigurator), nameof(HarvestablePOIConfigurator.MakeConfiguration)),
                nameof(MakeConfiguration_Postfix), "HarvestablePOIConfigurator.MakeConfiguration");
            Postfix(AccessTools.Method(typeof(LargeImpactorEvent), nameof(LargeImpactorEvent.GetImpactTime)), nameof(GetImpactTime_Postfix), "LargeImpactorEvent.GetImpactTime");
            Postfix(AccessTools.Method(typeof(LargeImpactorEvent), "CreateSpacedOutImpactorInstance"), nameof(CreateSpacedOutImpactorInstance_Postfix),
                "LargeImpactorEvent.CreateSpacedOutImpactorInstance");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            Postfix(AccessTools.Method(typeof(OfflineWorldGen), nameof(OfflineWorldGen.OnError)), nameof(OfflineWorldGen_OnError_Postfix), "OfflineWorldGen.OnError");
        }

        private static void OfflineWorldGen_OnError_Postfix(OfflineWorldGen.ErrorInfo error)
        {
            try
            {
                if (IsActive)
                {
                    ColonyGeneration.GenerationError(error.errorDesc, error.exception);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.WorldGenError", e);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Entry
        // ------------------------------------------------------------------------------------------------

        private static bool MainMenu_NewGame_Prefix()
        {
            try
            {
                if (!IsActive)
                {
                    return true;
                }
                ProcGenGame.WorldGen.WaitForPendingLoadSettings();
                ColonySetup setup = ColonyGeneration.LastStartFailed && ColonyGeneration.LastStarted != null
                    ? ColonyGeneration.LastStarted.Clone()
                    : service.CreateFromCurrentSettings();
                Ui.NcWindow.Show(service, setup);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.NewGame", e);
                return true;
            }
        }

        private static void MainMenu_OnSpawn_Postfix()
        {
            try
            {
                ColonyGeneration.MainMenuShown();
                ColonyCatalog.ClearCaches();
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.MainMenu", e);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Generation
        // ------------------------------------------------------------------------------------------------

        private static bool DoWorldMixing_Prefix(ClusterLayout layout, int seed, bool isRunningWorldgenDebug, ref MutatedClusterLayout __result)
        {
            try
            {
                return ColonyGeneration.DoWorldMixing(layout, seed, isRunningWorldgenDebug, ref __result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.DoWorldMixing", e);
                return true;
            }
        }

        private static void WorldGen_Ctor_Prefix(WorldPlacement world, ref List<string> chosenWorldTraits)
        {
            try
            {
                ColonyGeneration.WorldGenCtor(world, ref chosenWorldTraits);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.WorldGenCtor", e);
            }
        }

        /// <summary>Before the scenario story traits look at the worlds (ScenarioTraitHost's postfix).</summary>
        [HarmonyPriority(Priority.First)]
        private static void Cluster_Ctor_First_Postfix(ProcGenGame.Cluster __instance)
        {
            try
            {
                if (IsActive)
                {
                    ColonyGeneration.ClusterCreated(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.ClusterFirst", e);
            }
        }

        /// <summary>After every other change, including the Demolior story trait's fixed trait.</summary>
        [HarmonyPriority(Priority.Last)]
        private static void Cluster_Ctor_Last_Postfix(ProcGenGame.Cluster __instance)
        {
            try
            {
                if (IsActive)
                {
                    ColonyGeneration.ClusterCreatedLast(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.ClusterLast", e);
            }
        }

        private static bool AssignClusterLocations_Prefix(ProcGenGame.Cluster __instance, ref bool __result)
        {
            try
            {
                return ColonyGeneration.AssignClusterLocations(__instance, ref __result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.AssignClusterLocations", e);
                return true;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // New colony
        // ------------------------------------------------------------------------------------------------

        private static void OnWorldGenComplete_Prefix(ProcGenGame.Cluster clusterLayout)
        {
            try
            {
                if (IsActive)
                {
                    ColonyGeneration.WorldGenComplete(clusterLayout);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.WorldGenComplete", e);
            }
        }

        private static void SetWorldDetails_Prefix(ProcGenGame.WorldGen world)
        {
            try
            {
                if (IsActive)
                {
                    ColonyGeneration.SetWorldDetails(world);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.SetWorldDetails", e);
            }
        }

        private static void MakeConfiguration_Postfix(HarvestablePOIConfigurator __instance, HarvestablePOIConfigurator.HarvestablePOIInstanceConfiguration __result)
        {
            try
            {
                if (IsActive)
                {
                    ColonyGeneration.MakeConfiguration(__instance, __result);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.MakeConfiguration", e);
            }
        }

        private static void CreateSpacedOutImpactorInstance_Postfix(LargeImpactorEvent.StatesInstance smi, UnityEngine.GameObject __result)
        {
            try
            {
                if (IsActive && __result != null)
                {
                    DemoliorStoryTrait.AimNew(__result, smi.eventInstance.worldId);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.DemoliorAimNew", e);
            }
        }

        private static void GetImpactTime_Postfix(ref float __result)
        {
            try
            {
                ColonyGeneration.ImpactTime(ref __result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.ImpactTime", e);
            }
        }

        private static void Game_OnSpawn_Postfix()
        {
            try
            {
                ColonyGeneration.ColonySpawned();
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.GameSpawn", e);
            }
        }
    }
}
