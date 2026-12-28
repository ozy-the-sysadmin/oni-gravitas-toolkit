using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>An asteroid or a rocket's inside, with the Duplicants there now.</summary>
    internal sealed class PcPlace
    {
        public int World;
        public string Name;
        public Sprite Icon;
        public readonly List<MinionIdentity> Crew = new List<MinionIdentity>();
    }

    /// <summary>The places Duplicants live in, as the management windows list them.</summary>
    internal static class PcPlaces
    {
        /// <summary>
        /// The asteroids in the game's hotkey order, then the rockets. An asteroid without Duplicants is listed only when
        /// it is the one on screen or <paramref name="always"/> says so.
        /// </summary>
        public static List<PcPlace> List(Predicate<int> always)
        {
            List<PcPlace> places = new List<PcPlace>();
            ClusterManager clusters = ClusterManager.Instance;
            List<int> asteroids = new List<int>();
            PcColumnData.Asteroids(asteroids);
            foreach (int id in asteroids)
            {
                PcPlace place = Of(clusters.GetWorld(id));
                if (place.Crew.Count > 0 || id == clusters.activeWorldId || always(id))
                {
                    places.Add(place);
                }
            }
            foreach (WorldContainer world in clusters.WorldContainers)
            {
                if (world != null && world.IsModuleInterior)
                {
                    places.Add(Of(world));
                }
            }
            return places;
        }

        private static PcPlace Of(WorldContainer world)
        {
            ClusterGridEntity entity = world.GetComponent<ClusterGridEntity>();
            PcPlace place = new PcPlace
            {
                World = world.id,
                Name = entity != null && world.IsModuleInterior ? entity.Name : world.GetProperName(),
                Icon = entity != null ? entity.GetUISprite() : null,
            };
            foreach (MinionIdentity who in Components.LiveMinionIdentities.GetWorldItems(world.id))
            {
                if (who != null)
                {
                    place.Crew.Add(who);
                }
            }
            place.Crew.Sort((a, b) => string.Compare(a.GetProperName(), b.GetProperName(), StringComparison.CurrentCulture));
            return place;
        }

        /// <summary>The Duplicants kept inside something (a base-game rocket, a cryotank), of one world or of all.</summary>
        public static List<StoredMinionIdentity> Away(int world = -1)
        {
            return Components.MinionStorages.Items.Where(storage => world < 0 || storage.GetMyWorldId() == world).SelectMany(storage => storage.GetStoredMinionInfo())
                .Select(info => info.serializedMinion?.Get<StoredMinionIdentity>()).Where(who => who != null).ToList();
        }

        /// <summary>The Duplicant's face, from their personality.</summary>
        public static Sprite Face(MinionIdentity who) => Face(who.personalityResourceId);

        public static Sprite Face(HashedString id)
        {
            Personality personality = Db.Get().Personalities.TryGet(id);
            return personality != null ? personality.GetMiniIcon() : null;
        }

        /// <summary>Drops what is kept, by world id, for asteroids and rockets that are gone.</summary>
        public static void Prune<T>(Dictionary<int, T> kept)
        {
            List<int> gone = null;
            foreach (int world in kept.Keys)
            {
                if (ClusterManager.Instance.GetWorld(world) == null)
                {
                    (gone = gone ?? new List<int>()).Add(world);
                }
            }
            gone?.ForEach(world => kept.Remove(world));
        }
    }
}
