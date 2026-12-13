using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using KSerialization;
using GravitasToolkit.Core;

// The component keeps the namespace and name saves know it by.
namespace GravitasToolkit.Features
{
    /// <summary>
    /// The real identity of a Duplicant with one of this mod's personalities, saved beside the base-game stand-in the
    /// save file holds (<see cref="ModPersonalitySaves"/>). Its type name, GravitasToolkit.Features.ExtraDuplicantIdentity,
    /// is what saves store: it must not change.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class ExtraDuplicantIdentity : KMonoBehaviour
    {
        /// <summary>Our personality id (Personality.Id).</summary>
        [Serialize]
        public string Personality;

        /// <summary>Our hair accessory id ("hair_gt_..."), or null if the Duplicant wore a base-game hairstyle.</summary>
        [Serialize]
        public string Hair;

        [OnDeserialized]
        private void OnDeserialized()
        {
            try
            {
                ModPersonalitySaves.Restore(this);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModPersonalitySaves.Restore", e);
            }
        }
    }

    /// <summary>
    /// Save safety for Duplicants with one of this mod's personalities (Extra Duplicants, the Space cryo pod's sleepers).
    /// A save must load without this mod, and the game cannot spawn a Duplicant whose personality or hairstyle it does
    /// not know (MinionIdentity.OnSpawn throws; Accessorizer.OnSpawn calls Debug.LogError). So, around every save (the
    /// save bracket of each feature that uses this), each such Duplicant is written as a base-game stand-in
    /// (personality, name key and hairstyle of a base-game Duplicant of the same gender) and its real identity goes into
    /// <see cref="ExtraDuplicantIdentity"/>. Loaded with the mod, that component puts the real identity back (its
    /// OnDeserialized runs after the identity's and the accessorizer's own data are read, and before anything spawns).
    /// Loaded without the mod, the game skips the component's data and the Duplicant is a base-game one that keeps its
    /// name. The component is declared optional on the Duplicant prefabs (<see cref="PrefabComponents.KeepIfSaved{T}"/>):
    /// only Duplicants saved with it get it back. Several features may install the bracket: it swaps once.
    /// </summary>
    internal static class ModPersonalitySaves
    {
        private const string HatPrefix = "hat_";

        /// <summary>What a Duplicant had before the save, put back after it.</summary>
        private struct Swapped
        {
            public KMonoBehaviour Owner;
            public HashedString Personality;
            public string NameKey;
            public List<ResourceRef<Accessory>> Accessories;
            public Accessory[] Original;
        }

        private static readonly List<Swapped> swapped = new List<Swapped>();

        /// <summary>Personality ids registered by features other than Extra Duplicants (whose own come from its loader).</summary>
        private static readonly HashSet<string> registered = new HashSet<string>();

        /// <summary>The swap is done for the save being written (a second bracket does nothing).</summary>
        private static bool inSave;

        /// <summary>Marks a personality of this mod: Duplicants with it are saved as stand-ins. Register it at every start.</summary>
        internal static void Register(string personalityId)
        {
            registered.Add(personalityId);
        }

        internal static bool IsOurs(Personality p) => p != null && (registered.Contains(p.Id) || HairstyleContentLoader.IsBuiltIn(p));

        /// <summary>
        /// Before the save is written: every Duplicant with one of our personalities becomes its stand-in: living ones,
        /// dead ones not yet buried (MinionIdentities holds both; a grave keeps only the name and a base-game headstone)
        /// and stored ones (rocket and cryo storage: StoredMinionIdentities).
        /// </summary>
        internal static void BeforeSave()
        {
            if (inSave)
            {
                return;
            }
            inSave = true;
            swapped.Clear();
            foreach (MinionIdentity m in Components.MinionIdentities.Items)
            {
                if (m != null)
                {
                    Swap(m, m.personalityResourceId, m.nameStringKey, m.GetComponent<Accessorizer>()?.GetAccessories(),
                        (p, k) => { m.personalityResourceId = p; m.nameStringKey = k; });
                }
            }
            foreach (StoredMinionIdentity s in Components.StoredMinionIdentities.Items)
            {
                if (s != null)
                {
                    Swap(s, s.personalityResourceId, s.nameStringKey, s.accessories,
                        (p, k) => { s.personalityResourceId = p; s.nameStringKey = k; });
                }
            }
        }

        /// <summary>After the save is written: everything back as it was.</summary>
        internal static void AfterSave()
        {
            if (!inSave)
            {
                return;
            }
            inSave = false;
            foreach (Swapped s in swapped)
            {
                if (s.Owner == null)
                {
                    continue;
                }
                if (s.Owner is MinionIdentity m)
                {
                    m.personalityResourceId = s.Personality;
                    m.nameStringKey = s.NameKey;
                }
                else if (s.Owner is StoredMinionIdentity st)
                {
                    st.personalityResourceId = s.Personality;
                    st.nameStringKey = s.NameKey;
                }
                if (s.Accessories != null)
                {
                    s.Accessories.Clear();
                    s.Accessories.AddRange(s.Original.Select(a => new ResourceRef<Accessory>(a)));
                }
            }
            swapped.Clear();
        }

        private static void Swap(KMonoBehaviour owner, HashedString personalityId, string nameKey, List<ResourceRef<Accessory>> accessories,
            Action<HashedString, string> set)
        {
            Personality ours = Db.Get().Personalities.TryGet(personalityId);
            if (!IsOurs(ours))
            {
                return;
            }
            Personality stand = StandIn(ours);
            if (stand == null)
            {
                return;
            }
            StandInHair(stand, out Accessory hair, out Accessory hatHair);
            if (hair == null || hatHair == null)
            {
                return;
            }
            ExtraDuplicantIdentity id = owner.gameObject.AddOrGet<ExtraDuplicantIdentity>();
            id.Personality = ours.Id;
            id.Hair = null;
            var record = new Swapped { Owner = owner, Personality = personalityId, NameKey = nameKey, Accessories = accessories };
            if (accessories != null)
            {
                record.Original = accessories.Select(r => r.Get()).ToArray();
                for (int i = 0; i < accessories.Count; i++)
                {
                    Accessory a = accessories[i].Get();
                    if (a == null || !a.Id.StartsWith(HairLayer.HairPrefix, StringComparison.Ordinal)
                        && !a.Id.StartsWith(HatPrefix + HairLayer.HairPrefix, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    bool hat = a.Id.StartsWith(HatPrefix, StringComparison.Ordinal);
                    if (!hat)
                    {
                        id.Hair = a.Id;
                    }
                    accessories[i] = new ResourceRef<Accessory>(hat ? hatHair : hair);
                }
            }
            set(stand.IdHash, stand.nameStringKey);
            swapped.Add(record);
        }

        /// <summary>Loading with the mod: back to our personality and hairstyle before anything spawns.</summary>
        internal static void Restore(ExtraDuplicantIdentity id)
        {
            Personality ours = string.IsNullOrEmpty(id.Personality) ? null : Db.Get().Personalities.TryGet(id.Personality);
            if (!IsOurs(ours))
            {
                return;
            }
            MinionIdentity m = id.GetComponent<MinionIdentity>();
            StoredMinionIdentity st = id.GetComponent<StoredMinionIdentity>();
            List<ResourceRef<Accessory>> accessories;
            if (m != null)
            {
                m.personalityResourceId = ours.IdHash;
                m.nameStringKey = ours.nameStringKey;
                accessories = id.GetComponent<Accessorizer>()?.GetAccessories();
            }
            else if (st != null)
            {
                st.personalityResourceId = ours.IdHash;
                st.nameStringKey = ours.nameStringKey;
                accessories = st.accessories;
            }
            else
            {
                return;
            }
            Database.AccessorySlots slots = Db.Get().AccessorySlots;
            Accessory hair = id.Hair == null ? null : slots.Hair.Lookup(id.Hair);
            Accessory hatHair = id.Hair == null ? null : slots.HatHair.Lookup(HatPrefix + id.Hair);
            if (accessories == null || hair == null || hatHair == null)
            {
                return;
            }
            var standIns = accessories.Select(r => r.Get())
                .Where(a => a != null && (a.slot == slots.Hair && a != hair || a.slot == slots.HatHair && a != hatHair)).ToList();
            Accessorizer accessorizer = m != null ? id.GetComponent<Accessorizer>() : null;
            if (accessorizer == null)
            {
                // A stored Duplicant: only its list.
                accessories.RemoveAll(r => standIns.Contains(r.Get()));
                accessories.Add(new ResourceRef<Accessory>(hair));
                accessories.Add(new ResourceRef<Accessory>(hatHair));
                return;
            }
            foreach (Accessory a in standIns)
            {
                accessorizer.RemoveAccessory(a);
            }
            // AddAccessory also sets the symbol overrides (the accessorizer applied the stand-in's on its own load).
            accessorizer.AddAccessory(hair);
            accessorizer.AddAccessory(hatHair);
        }

        /// <summary>A base-game Duplicant of the same model, of the same gender when there is one, always the same for one of ours.</summary>
        private static Personality StandIn(Personality ours)
        {
            uint hash = 0;
            foreach (char c in ours.Id)
            {
                hash = hash * 31 + c;
            }
            return StandIn(ours.model, ours.genderStringKey, hash, withDlc: false);
        }

        /// <summary>
        /// A game personality of <paramref name="model"/>, of <paramref name="gender"/> when there is one, picked by
        /// <paramref name="hash"/>: the same hash always gives the same one, different hashes spread over the pool.
        /// Without <paramref name="withDlc"/> only base-game ones (no required DLC), else any enabled one.
        /// </summary>
        internal static Personality StandIn(Tag model, string gender, uint hash, bool withDlc)
        {
            List<Personality> pool = Db.Get().Personalities.resources
                .Where(p => p.model == model && (withDlc || string.IsNullOrEmpty(p.requiredDlcId)) && !p.Disabled && !IsOurs(p)
                    && !HairstyleContentLoader.IsContentPersonality(p))
                .ToList();
            List<Personality> same = pool.Where(p => p.genderStringKey == gender).ToList();
            if (same.Count > 0)
            {
                pool = same;
            }
            if (pool.Count == 0)
            {
                return null;
            }
            int index = (int)(hash % (uint)pool.Count);
            return pool.OrderBy(p => p.Id, StringComparer.Ordinal).ElementAt(index);
        }

        private static void StandInHair(Personality stand, out Accessory hair, out Accessory hatHair)
        {
            Database.AccessorySlots slots = Db.Get().AccessorySlots;
            KCompBuilder.BodyData body = MinionStartingStats.CreateBodyData(stand);
            hair = slots.Hair.Lookup(body.hair);
            hatHair = slots.HatHair.Lookup(HatPrefix + HashCache.Get().Get(body.hair));
        }
    }
}
