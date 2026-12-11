using System.Collections.Generic;

namespace GravitasToolkit.Features.Space
{
    /// <summary>Who is aboard a rocket: the Duplicants in its interior world (passenger assignments are not people aboard).</summary>
    internal static class SpaceCrew
    {
        /// <summary>Fills <paramref name="crew"/> with the Duplicants in the craft's interior; empty for a rocket without one.</summary>
        public static void Get(Clustercraft craft, List<MinionIdentity> crew)
        {
            crew.Clear();
            WorldContainer world = craft != null && craft.ModuleInterface != null ? craft.ModuleInterface.GetInteriorWorld() : null;
            if (world != null)
            {
                Components.LiveMinionIdentities.GetWorldItems(crew, world.id);
            }
        }

        /// <summary>The craft is in space and not travelling.</summary>
        public static bool IsStopped(Clustercraft craft) => craft != null && craft.Status == Clustercraft.CraftStatus.InFlight && !craft.IsFlightInProgress();

        /// <summary>Whether anyone aboard carries a tag (the trait tags of SpaceTraits).</summary>
        public static bool AnyoneTagged(Clustercraft craft, Tag tag, List<MinionIdentity> scratch)
        {
            Get(craft, scratch);
            foreach (MinionIdentity minion in scratch)
            {
                if (minion != null && minion.HasTag(tag))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
