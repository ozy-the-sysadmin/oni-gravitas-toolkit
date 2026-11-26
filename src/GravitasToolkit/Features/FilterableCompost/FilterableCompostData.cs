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

        private readonly HashSet<Tag> chosen = new HashSet<Tag>();

        public int Count => chosen.Count;

        public bool Contains(Tag kind) => chosen.Contains(kind);

        public void Set(Tag kind, bool on)
        {
            bool changed = on ? chosen.Add(kind) : chosen.Remove(kind);
            if (changed)
            {
                kinds.Clear();
                foreach (Tag tag in chosen)
                {
                    kinds.Add(tag.Name);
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
            chosen.Clear();
            if (kinds == null)
            {
                kinds = new List<string>();
            }
            foreach (string id in kinds)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    chosen.Add(new Tag(id));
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
