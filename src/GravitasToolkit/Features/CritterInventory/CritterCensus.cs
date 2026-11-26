using System;
using System.Collections.Generic;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>A kind of critter as listed: the adult prefab (so each morph is its own kind) and tame or wild.</summary>
    internal struct CritterKind : IEquatable<CritterKind>
    {
        public readonly Tag Adult;
        public readonly bool Tame;

        public CritterKind(Tag adult, bool tame)
        {
            Adult = adult;
            Tame = tame;
        }

        public bool Equals(CritterKind other) => Tame == other.Tame && Adult == other.Adult;

        public override bool Equals(object obj) => obj is CritterKind other && Equals(other);

        public override int GetHashCode() => (Adult.GetHashCode() * 2) + (Tame ? 1 : 0);
    }

    /// <summary>How many critters of one kind are on the counted world.</summary>
    internal sealed class CritterCount
    {
        public int Adults;
        public int Babies;
        public int Eggs;

        public int Critters => Adults + Babies;
    }

    /// <summary>
    /// Counts the critters of one world. Critters are the creature brains (Components.Brains holds every
    /// spawned brain, Duplicants' too) that are not robots; eggs are the running incubation monitors
    /// (Components.IncubationMonitors). Both lists are kept by the game, so a count is one pass over
    /// them and is redone at most about once a second, when a panel asks for it.
    /// </summary>
    internal static class CritterCensus
    {
        private const float MinSecondsBetweenCounts = 0.9f;

        private struct PrefabInfo
        {
            public Tag Adult;
            public bool Baby;
            public bool Tameable;
        }

        private static readonly Dictionary<Tag, PrefabInfo> prefabInfo = new Dictionary<Tag, PrefabInfo>();
        private static readonly Dictionary<CritterKind, CritterCount> counts = new Dictionary<CritterKind, CritterCount>();
        private static int countedWorld = -1;
        private static float nextCount = float.MinValue;
        private static Amount wildness;

        /// <summary>The counts of the world last counted; entries with zero critters stay in the table.</summary>
        public static Dictionary<CritterKind, CritterCount> Counts => counts;

        /// <summary>Bumped whenever a kind is seen for the first time, so screens know to add a row.</summary>
        public static int KindsVersion { get; private set; }

        /// <summary>Forgets the counts (after a colony load or a world change).</summary>
        public static void Invalidate()
        {
            nextCount = float.MinValue;
        }

        /// <summary>Counts the active world again if the last count is old or was for another world.</summary>
        public static void EnsureCounted()
        {
            if (ClusterManager.Instance == null)
            {
                return;
            }
            int world = ClusterManager.Instance.activeWorldId;
            float now = Time.unscaledTime;
            if (world == countedWorld && now < nextCount)
            {
                return;
            }
            countedWorld = world;
            nextCount = now + MinSecondsBetweenCounts;
            Count(world);
        }

        public static CritterCount Get(CritterKind kind)
        {
            return counts.TryGetValue(kind, out CritterCount count) ? count : null;
        }

        private static void Count(int world)
        {
            foreach (CritterCount count in counts.Values)
            {
                count.Adults = 0;
                count.Babies = 0;
                count.Eggs = 0;
            }
            List<Brain> brains = Components.Brains.Items;
            for (int i = 0; i < brains.Count; i++)
            {
                if (TryClassify(brains[i], world, out CritterKind kind, out bool baby))
                {
                    CritterCount count = GetOrAdd(kind);
                    if (baby)
                    {
                        count.Babies++;
                    }
                    else
                    {
                        count.Adults++;
                    }
                }
            }
            List<IncubationMonitor.Instance> eggs = Components.IncubationMonitors.Items;
            for (int i = 0; i < eggs.Count; i++)
            {
                if (TryClassifyEgg(eggs[i], world, out CritterKind kind))
                {
                    GetOrAdd(kind).Eggs++;
                }
            }
        }

        private static CritterCount GetOrAdd(CritterKind kind)
        {
            if (!counts.TryGetValue(kind, out CritterCount count))
            {
                count = new CritterCount();
                counts.Add(kind, count);
                KindsVersion++;
            }
            return count;
        }

        /// <summary>Whether the brain is a living critter on the given world, and of which kind.</summary>
        public static bool TryClassify(Brain brain, int world, out CritterKind kind, out bool baby)
        {
            kind = default;
            baby = false;
            if (brain == null || !(brain is CreatureBrain))
            {
                return false;
            }
            KPrefabID id = brain.prefabId != null ? brain.prefabId : brain.GetComponent<KPrefabID>();
            if (id == null || id.HasTag(GameTags.Robot) || id.HasTag(GameTags.Dead) || brain.GetMyWorldId() != world)
            {
                return false;
            }
            PrefabInfo info = GetInfo(id.PrefabTag);
            // Only a critter that can be tamed has a wildness to lose; the others always count as wild.
            kind = new CritterKind(info.Adult, info.Tameable && !id.HasTag(GameTags.Creatures.Wild));
            baby = info.Baby;
            return true;
        }

        private static bool TryClassifyEgg(IncubationMonitor.Instance egg, int world, out CritterKind kind)
        {
            kind = default;
            if (egg == null || egg.def == null || !egg.def.spawnedCreature.IsValid || egg.gameObject == null
                || egg.GetMyWorldId() != world)
            {
                return false;
            }
            PrefabInfo info = GetInfo(egg.def.spawnedCreature);
            bool tame = false;
            if (info.Tameable)
            {
                // An egg carries the wildness its baby will hatch with (IncubationMonitor.SpawnBaby copies it).
                if (wildness == null)
                {
                    wildness = Db.Get().Amounts.Wildness;
                }
                AmountInstance amount = wildness.Lookup(egg.gameObject);
                tame = amount != null && amount.value <= 0f;
            }
            kind = new CritterKind(info.Adult, tame);
            return true;
        }

        private static PrefabInfo GetInfo(Tag prefab)
        {
            if (prefabInfo.TryGetValue(prefab, out PrefabInfo info))
            {
                return info;
            }
            info = new PrefabInfo { Adult = prefab };
            GameObject go = Assets.TryGetPrefab(prefab);
            if (go != null)
            {
                BabyMonitor.Def babyDef = go.GetDef<BabyMonitor.Def>();
                if (babyDef != null && babyDef.adultPrefab.IsValid)
                {
                    info.Baby = true;
                    info.Adult = babyDef.adultPrefab;
                    GameObject adult = Assets.TryGetPrefab(babyDef.adultPrefab);
                    info.Tameable = (adult != null ? adult : go).GetDef<WildnessMonitor.Def>() != null;
                }
                else
                {
                    info.Tameable = go.GetDef<WildnessMonitor.Def>() != null;
                }
            }
            prefabInfo[prefab] = info;
            return info;
        }

        /// <summary>Fills the list with the critters of one kind on the given world (for cycling the selection).</summary>
        public static void Collect(CritterKind kind, int world, List<Brain> into)
        {
            into.Clear();
            List<Brain> brains = Components.Brains.Items;
            for (int i = 0; i < brains.Count; i++)
            {
                if (TryClassify(brains[i], world, out CritterKind found, out _) && found.Equals(kind))
                {
                    into.Add(brains[i]);
                }
            }
        }
    }
}
