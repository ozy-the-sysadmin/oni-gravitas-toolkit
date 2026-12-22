using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// How many free skill points a Duplicant had when the player last looked at their skill tree. On Duplicant and
    /// stored-Duplicant prefabs while <see cref="QuietSkillPoints"/> is on; carried through minion storage like
    /// <see cref="SkillQueueList"/>.
    ///
    /// The type name (namespace + class) is the key of the saved data; do not rename or move it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SkillPointsSeen : KMonoBehaviour, StoredMinionIdentity.IStoredMinionExtension
    {
        [Serialize]
        private int points;

        public int Points
        {
            get => points;
            set => points = value;
        }

        public void PushTo(StoredMinionIdentity destination)
        {
            if (destination != null)
            {
                destination.gameObject.AddOrGet<SkillPointsSeen>().points = points;
            }
        }

        public void PullFrom(StoredMinionIdentity source)
        {
            if (source != null && source.TryGetComponent(out SkillPointsSeen stored))
            {
                points = stored.points;
            }
        }

        public void AddStoredMinionGameObjectRequirements(GameObject storedMinionGameObject)
        {
            storedMinionGameObject.AddOrGet<SkillPointsSeen>();
        }
    }
}
