using System.Collections.Generic;
using ProcGen;
using GravitasToolkit.Features.NewColony;

namespace GravitasToolkit.Features
{
    using World = ProcGen.World;

    /// <summary>
    /// What the scenario story traits (DemoliorStoryTrait, GeothermalStoryTrait, MinnowStoryTrait) need to know about a
    /// cluster being generated: the asteroids and set-piece choices of the armed New colony setup, or the
    /// cluster's own when none is armed. Read-only view; the setup lives in <see cref="ColonyGeneration"/>.
    /// </summary>
    internal static class ClusterSetupModel
    {
        public const string GeothermalImperativeTag = ColonyCatalog.GeothermalImperativeTag;
        public const string DemoliorImperativeTag = ColonyCatalog.DemoliorImperativeTag;
        public const string MinnowImperativeTag = ColonyCatalog.MinnowImperativeTag;

        public static ClusterLayout Original(string clusterId) => ColonyCatalog.Layout(clusterId);

        /// <summary>The set-piece choices of the armed setup for this cluster, or null.</summary>
        public static ClusterSetupState Get(string clusterId)
        {
            ColonySetup setup = ColonyGeneration.ArmedSetup(clusterId);
            return setup == null ? null : new ClusterSetupState { RemoveGeothermal = setup.RemoveGeothermal, RemoveDemolior = setup.RemoveDemolior };
        }

        public static bool HasGeothermal(World world) => ColonyLandmarks.WorldHasGeothermal(world);

        public static bool HasDemolior(World world) => ColonyLandmarks.WorldHasDemolior(world);

        public static bool HasMinnow(World world) => ColonyLandmarks.WorldHasMinnow(world);

        /// <summary>The asteroids the cluster will have: the armed setup's, else the layout's own.</summary>
        public static List<World> EffectiveWorlds(ClusterLayout layout, out ClusterSetupState state)
        {
            List<World> worlds = new List<World>();
            state = null;
            if (layout?.worldPlacements == null)
            {
                return worlds;
            }
            ColonySetup setup = ColonyGeneration.ArmedSetup(layout.filePath);
            state = Get(layout.filePath);
            if (setup != null)
            {
                foreach (AsteroidSetup asteroid in setup.Asteroids)
                {
                    World world = ColonyCatalog.WorldData(asteroid.World);
                    if (world != null)
                    {
                        worlds.Add(world);
                    }
                }
                return worlds;
            }
            foreach (WorldPlacement placement in layout.worldPlacements)
            {
                World world = ColonyCatalog.WorldData(placement.world);
                if (world != null)
                {
                    worlds.Add(world);
                }
            }
            return worlds;
        }

        /// <summary>The player left Demolior out where the cluster or one of its asteroids brings it.</summary>
        public static bool DemoliorRemoved(ClusterLayout original, ClusterSetupState state)
        {
            if (original == null || state == null || !state.RemoveDemolior)
            {
                return false;
            }
            if (original.clusterTags != null && original.clusterTags.Contains(DemoliorImperativeTag))
            {
                return true;
            }
            return EffectiveWorlds(original, out _).Exists(HasDemolior);
        }
    }
}
