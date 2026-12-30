using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The colony's auto-compost choice, saved with the colony on the SaveGame object. Kinds are kept as
    /// prefab id strings so the data stays readable whatever happens to the item types; a save loaded
    /// without the mod skips this unknown component.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class FilterableCompostData : KMonoBehaviour
    {
        /// <summary>The live colony's data, or null outside a colony.</summary>
        public static FilterableCompostData Instance { get; private set; }

        [Serialize]
        private List<string> kinds = new List<string>();

        /// <summary>What a Compost takes unasked (Polluted Dirt, Rot Piles) and the player unticked.</summary>
        [Serialize]
        private List<string> refused = new List<string>();

        private readonly HashSet<Tag> chosen = new HashSet<Tag>();
        private readonly HashSet<Tag> refusedKinds = new HashSet<Tag>();

        public int Count => chosen.Count;

        public bool Contains(Tag kind) => chosen.Contains(kind);

        public void Set(Tag kind, bool on) => Set(chosen, kinds, kind, on);

        public bool Refuses(Tag kind) => refusedKinds.Contains(kind);

        public void SetRefused(Tag kind, bool on) => Set(refusedKinds, refused, kind, on);

        public IEnumerable<Tag> Refused => refusedKinds;

        private static void Set(HashSet<Tag> set, List<string> saved, Tag kind, bool on)
        {
            if (on ? set.Add(kind) : set.Remove(kind))
            {
                saved.Clear();
                foreach (Tag tag in set)
                {
                    saved.Add(tag.Name);
                }
            }
        }

        public IEnumerable<Tag> Kinds => chosen;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
            FilterableCompost.OnColonyStarting();
        }

        [OnDeserialized]
        private void OnDeserialized()
        {
            kinds = kinds ?? new List<string>();
            refused = refused ?? new List<string>();
            Read(kinds, chosen);
            Read(refused, refusedKinds);
        }

        private static void Read(List<string> saved, HashSet<Tag> set)
        {
            set.Clear();
            foreach (string id in saved)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    set.Add(new Tag(id));
                }
            }
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }
    }
}
